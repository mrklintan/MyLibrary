using MyLibrary.Scanning;
using MyLibrary.Undo;
using System.Text.Json;
using TagLib.Id3v2;

namespace MyLibrary.Data;

public sealed record BatchFailure(string Path,string Reason);
public sealed record BatchResult(IReadOnlyList<string> Saved,IReadOnlyList<BatchFailure> Failures);

public partial class Library
{
    public BatchResult WriteBatch(BatchTagPlan plan,CancellationToken cancel=default,IProgress<BatchProgress>? progress=null,UndoHistory? history=null)
    {
        if(!plan.Valid)throw new ArgumentException(nameof(plan));
        var saved=new List<string>();
        var failures=new List<BatchFailure>();
        long step=0;
        foreach(var update in plan.Updates){
            if(cancel.IsCancellationRequested)break;
            try{
                step=WriteBatchFile(update,history,step).Step;
                saved.Add(update.File.Path);
            }
            catch(Exception e) when(e is not OutOfMemoryException){failures.Add(new(update.File.Path,e.Message));}
            progress?.Report(new(saved.Count+failures.Count,plan.Changed));
        }
        if(step!=0)history!.Prune();
        return new(saved,failures);
    }

    sealed record BatchFrames(BatchKey[] Keys,byte[] Before,byte[] After);
    static byte[] Capture(Tag tag,BatchKey[] keys)
    {
        var subset=new Tag{Version=tag.Version};
        foreach(var frame in tag.GetFrames().Where(f=>keys.Any(k=>BatchTags.Matches(f,k))))subset.AddFrame(frame);
        return subset.IsEmpty?[]:subset.Render().Data;
    }

    FileVersion ReplayBatch(UndoItem item,bool redo)
    {
        var data=JsonSerializer.Deserialize<BatchFrames>(item.Memberships!)!;
        var file=BatchTags.Read(item.NewPath,new());
        if(file.Version!=new FileVersion(item.Stamp,item.Size))throw new IOException("Filen har ändrats sedan dess.");
        return WriteBatchFile(new(file,[]),null,0,data,redo).Version;
    }

    (FileVersion Version,long Step) WriteBatchFile(BatchUpdate update,UndoHistory? history,long step,BatchFrames? replay=null,bool redo=false)
    {
        string path=update.File.Path;
        var version=update.File.Version!;
        var fields=new Dictionary<BatchKey,BatchFieldType>();
        var current=BatchTags.Read(path,fields);
        if(current.Skip==BatchSkip.ReadOnly)throw new IOException("Filen är skrivskyddad.");
        if(current.Skip==BatchSkip.Missing)throw new FileNotFoundException("Filen finns inte längre.",path);
        if(current.Skip==BatchSkip.ReadError)throw new IOException(current.Error);
        if(current.Skip!=BatchSkip.None || current.Version!=version ||
            update.Changes.Any(x=>current.Values.GetValueOrDefault(x.Key)!=x.Before ||
                fields.GetValueOrDefault(x.Key)==BatchFieldType.ReadOnly))
            throw new IOException("Filen har ändrats sedan dess.");
        string stage=Path.Combine(Path.GetDirectoryName(path)!,$".mylibrary-{Guid.NewGuid():N}.tmp");
        string mime="taglib/"+Path.GetExtension(path)[1..].ToLowerInvariant();
        try{
            var keys=replay?.Keys??update.Changes.Select(x=>x.Key).ToArray();
            byte[] before=[],after=[];
            File.Copy(path,stage);
            using(var audio=TagLib.File.Create(stage,mime,TagLib.ReadStyle.None)){
                var tag=(Tag)audio.GetTag(TagLib.TagTypes.Id3v2,true);
                if(!audio.TagTypesOnDisk.HasFlag(TagLib.TagTypes.Id3v2))
                    audio.GetTag(TagLib.TagTypes.Id3v1,false)?.CopyTo(tag,false);
                before=Capture(tag,keys);
                if(replay!=null){
                    var target=redo?replay.After:replay.Before;
                    if(!before.SequenceEqual(redo?replay.Before:replay.After))throw new IOException("Taggen har ändrats. Läs om listan.");
                    foreach(var frame in tag.GetFrames().Where(f=>keys.Any(k=>BatchTags.Matches(f,k))).ToList())tag.RemoveFrame(frame);
                    if(target.Length>0){
                        var subset=new Tag(new TagLib.ByteVector(target));
                        tag.Version=subset.Version;
                        foreach(var frame in subset.GetFrames())tag.AddFrame(frame);
                    }
                }
                // TagLib decodes bare slashes in v2.3 lists as separators, including AC/DC.
                if(tag.Version==3 && update.Changes.Any(x=>x.Key.Frame=="" &&
                    x.Key.Name is "Artist" or "Albumartist" or "Genre" or "Kompositör" &&
                    x.After?.Replace(" / ","").Contains('/')==true))tag.Version=4;
                foreach(var change in update.Changes)WriteBatchValue(tag,change);
                audio.Save();
            }
            var written=BatchTags.Read(stage,new(),mime);
            if(written.Skip!=BatchSkip.None || update.Changes.Any(x=>
                (written.Values.GetValueOrDefault(x.Key)?.Text??"")!=(x.After??"")))
                throw new IOException("Taggarna kunde inte verifieras.");
            if(history!=null || replay!=null){
                using var check=TagLib.File.Create(stage,mime,TagLib.ReadStyle.None);
                after=Capture((Tag)check.GetTag(TagLib.TagTypes.Id3v2,true),keys);
                if(replay!=null && !after.SequenceEqual(redo?replay.After:replay.Before))throw new IOException("Taggarna kunde inte verifieras.");
            }
            using var c=Open(pooling:history==null);
            if(history!=null)Exec(c,"ATTACH DATABASE $p0 AS journal",history.File);
            using var tx=c.BeginTransaction();
            using var row=Command(c,"SELECT stamp=$p1 AND size=$p2 AND error='' FROM songs WHERE path=$p0",path,version.Stamp,version.Size);
            var indexed=row.ExecuteScalar();
            if(indexed is 0L || indexed==null && ContainsFolder(c,Path.GetDirectoryName(path)!))
                throw new IOException("Filen eller indexet har ändrats. Läs om listan.");
            var result=CommitTagFile(path,stage,tx,version,saved=>{
                if(indexed!=null && Scanner.IndexFile(c,new FileInfo(path)) is {Length:>0} error)throw new IOException(error);
                if(history!=null){
                    var item=UndoItem.Tag(path,string.Join(", ",keys.Select(k=>k.Name)),
                        string.Join(", ",update.Changes.Select(x=>x.Before?.Text)),
                        string.Join(", ",update.Changes.Select(x=>x.After)),saved);
                    step=UndoHistory.InsertBatch(c,step,item with{Memberships=JsonSerializer.Serialize(new BatchFrames(keys,before,after))});
                }
            });
            return (result,step);
        }
        finally{File.Delete(stage);}
    }

    static void WriteBatchValue(Tag tag,BatchChange change)
    {
        string value=change.After??"";
        uint Count()=>value.Length==0?0:uint.Parse(value,System.Globalization.CultureInfo.InvariantCulture);
        if(change.Key.Frame!=""){
            var key=change.Key;
            TextInformationFrame? frame;
            if(key.Frame=="TXXX" && !string.IsNullOrWhiteSpace(key.Name) && !key.Name.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase)){
                frame=tag.GetFrames<UserTextInformationFrame>().SingleOrDefault(f=>f.Description==key.Name);
                if(frame==null && change.After!=null)tag.AddFrame(frame=new UserTextInformationFrame(key.Name));
            }
            else if(BatchTags.ExtraText(key.Frame))
                frame=TextInformationFrame.Get(tag,key.Frame,change.After!=null);
            else throw new ArgumentException(nameof(change));
            if(frame!=null){
                if(change.After==null)tag.RemoveFrame(frame);
                else frame.Text=[value];
            }
            return;
        }
        switch(change.Key.Name){
            case BatchTags.Tracks: tag.TrackCount=Count();break;
            case BatchTags.Discs: tag.DiscCount=Count();break;
            case "Kommentar" when tag.GetFrames<CommentsFrame>().SingleOrDefault() is {} comment:
                if(change.After==null)tag.RemoveFrame(comment);
                else comment.Text=value;
                break;
            default: WriteCell(tag,change.Key.Name,value);break;
        }
    }
}
