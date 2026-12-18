using MyLibrary.Scanning;
using MyLibrary.TagFileNames;
using TagLib.Id3v2;

namespace MyLibrary.Data;

public enum BatchFieldType { Text, MultiText, Number, ReadOnly }
public enum BatchSkip { None, Wave, Unsupported, Missing, ReadOnly, Changed, ReadError }
public readonly record struct BatchKey(string Name,string Frame="",int Occurrence=0);
public sealed record BatchField(BatchKey Key,BatchFieldType Type);
public sealed record BatchValue(string Text,string Frame="",string Description="",string Language="",long Size=0);
public sealed record BatchFile(string Path,FileVersion? Version,BatchSkip Skip,
    IReadOnlyDictionary<BatchKey,BatchValue> Values,string? Error=null,byte? Id3Version=null);
public sealed record BatchSummary(BatchField Field,string? CommonValue,int Present)
{
    public bool Mixed=>CommonValue==null;
}
public sealed record BatchSelection(IReadOnlyList<BatchFile> Files,IReadOnlyList<BatchSummary> Fields);
public readonly record struct BatchProgress(int Completed,int Total);

public static class BatchTags
{
    internal const string Tracks="Totalt antal spår",Discs="Totalt antal diskar";
    static readonly Dictionary<string,string[]> Frames=new(){
        ["Artist"]=["TPE1"],["Albumartist"]=["TPE2"],["Kompositör"]=["TCOM"],["Genre"]=["TCON"],
        ["Titel"]=["TIT2"],["Album"]=["TALB"],["Key"]=["TKEY"],["Kommentar"]=["COMM"],
        ["År"]=["TYER","TDRC"],["BPM"]=["TBPM"],["Spårnummer"]=["TRCK"],["Disknummer"]=["TPOS"]
    };
    internal static bool ExtraText(string id)=>id is "TPUB" or "TCOP" or "TIT1" or "TIT3" or "TSRC" or "TPE4" or "TEXT";
    internal static bool Matches(Frame frame,BatchKey key)
    {
        if(frame is UserTextInformationFrame u)return key.Frame=="TXXX"?u.Description==key.Name:
            key.Frame=="" && key.Name=="Energi" && u.Description.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase);
        string id=frame.FrameId.ToString();
        if(key.Frame!="")return key.Frame==id && ExtraText(id);
        if(key.Name==Tracks)return id=="TRCK";
        if(key.Name==Discs)return id=="TPOS";
        return Frames.TryGetValue(key.Name,out var ids) && ids.Contains(id);
    }
    static BatchFieldType Kind(string name)=>name switch{
        "Artist" or "Albumartist" or "Kompositör" or "Genre"=>BatchFieldType.MultiText,
        "År" or "BPM" or "Spårnummer" or "Disknummer" or "Energi" or Tracks or Discs=>BatchFieldType.Number,
        _=>BatchFieldType.Text
    };

    public static Task<BatchSelection> ReadAsync(IEnumerable<string> paths,CancellationToken cancel=default,IProgress<BatchProgress>? progress=null)
    {
        // Snapshot the caller's order before leaving the UI thread.
        var unique=paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return Task.Run(()=>{
            var files=new List<BatchFile>();
            var fields=TagFields.Tags.Select(t=>t.Name).Append(Tracks).Append(Discs)
                .ToDictionary(name=>new BatchKey(name),Kind);
            foreach(string path in unique){
                cancel.ThrowIfCancellationRequested();
                files.Add(Read(path,fields));
                progress?.Report(new(files.Count,unique.Length));
            }
            cancel.ThrowIfCancellationRequested();
            var summaries=new List<BatchSummary>();
            var editable=files.Where(f=>f.Skip==BatchSkip.None).ToArray();
            foreach(var (key,type) in fields){
                cancel.ThrowIfCancellationRequested();
                string? common="";
                int present=0;
                for(int i=0;i<editable.Length;i++){
                    if(editable[i].Values.TryGetValue(key,out var value))present++;
                    string text=value is {Text:"",Size:>0} && type==BatchFieldType.ReadOnly
                        ?value.Size+" B":value?.Text??"";
                    if(i==0)common=text;
                    else if(common!=text)common=null;
                }
                summaries.Add(new(new(key,type),common,present));
            }
            return new BatchSelection(files,summaries);
        },cancel);
    }

    public static BatchFile ReadOne(string path)=>Read(path,new());

    internal static BatchFile Read(string path,Dictionary<BatchKey,BatchFieldType> fields,string? mime=null)
    {
        var values=new Dictionary<BatchKey,BatchValue>();
        BatchFile Skip(BatchSkip reason,string? error=null)=>new(path,null,reason,new Dictionary<BatchKey,BatchValue>(),error);
        if(mime==null && !Scanner.Supported(path))return Skip(BatchSkip.Unsupported);
        if(Scanner.IsWave(path))return Skip(BatchSkip.Wave);
        try{
            var version=FileVersion.Read(path);
            bool readOnly=File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly);
            using var audio=mime==null?TagLib.File.Create(path,TagLib.ReadStyle.Average):TagLib.File.Create(path,mime,TagLib.ReadStyle.Average);
            // MPEG can expose a synthesized v2 tag even when the file only contains v1.
            var id3=audio.TagTypesOnDisk.HasFlag(TagLib.TagTypes.Id3v2)
                ?audio.GetTag(TagLib.TagTypes.Id3v2,false) as Tag:null;
            if(id3?.IsEmpty==true)id3=null;
            var tag=id3??audio.GetTag(TagLib.TagTypes.Id3v1,false);
            var extra=new Dictionary<BatchKey,BatchFieldType>();
            var frames=id3?.GetFrames().ToList()??[];
            foreach(var (_,name) in TagFields.Tags){
                string text=Library.ReadCell(tag,name);
                var matches=frames.Where(frame=>name=="Energi"
                    ?frame is UserTextInformationFrame u && string.Equals(u.Description,"EnergyLevel",StringComparison.OrdinalIgnoreCase)
                    :Frames[name].Contains(frame.FrameId.ToString())).ToList();
                var key=new BatchKey(name);
                if(matches.Count==0){
                    if(text.Length>0)values[key]=new(text);
                    continue;
                }
                bool protect=matches.Count>1;
                foreach(var frame in matches){
                    frames.Remove(frame);
                    if(frame is TextInformationFrame t && Kind(name)!=BatchFieldType.MultiText && t.Text.Length>1)protect=true;
                    if(name=="År" && frame is TextInformationFrame year && year.Text.Any(s=>s.Length>4))protect=true;
                }
                if(protect){
                    extra[key]=BatchFieldType.ReadOnly;
                    if(name is "Spårnummer" or "Disknummer")extra[new(name=="Spårnummer"?Tracks:Discs)]=BatchFieldType.ReadOnly;
                }
                values[key]=Describe(matches[0],text);
                if(name!="Energi")
                    for(int i=1;i<matches.Count;i++){
                        var duplicate=new BatchKey(name,matches[i].FrameId.ToString(),i);
                        extra[duplicate]=BatchFieldType.ReadOnly;
                        values[duplicate]=Describe(matches[i]);
                    }
            }
            if(tag?.TrackCount>0)values[new(Tracks)]=new(tag.TrackCount.ToString(),"TRCK");
            if(tag?.DiscCount>0)values[new(Discs)]=new(tag.DiscCount.ToString(),"TPOS");
            foreach(var frame in frames){
                var custom=frame as UserTextInformationFrame;
                string id=frame.FrameId.ToString();
                // GEOB order can differ between files. Match by description before numbering duplicates.
                var name=id=="GEOB" ? (frame as AttachmentFrame)?.Description??"" : custom?.Description??id;
                var key=new BatchKey(name,id);
                var first=key;
                while(values.ContainsKey(key))key=key with{Occurrence=key.Occurrence+1};
                if(key!=first)extra[first]=BatchFieldType.ReadOnly;
                extra[key]=key==first && frame is TextInformationFrame textFrame && textFrame.Text.Length<=1 &&
                    (custom!=null && !string.IsNullOrWhiteSpace(custom.Description) || ExtraText(id))
                    ?BatchFieldType.Text:BatchFieldType.ReadOnly;
                values[key]=Describe(frame);
            }
            if(FileVersion.Read(path)!=version)return Skip(BatchSkip.Changed);
            foreach(var (key,type) in extra)
                if(!fields.ContainsKey(key) || !readOnly && type==BatchFieldType.ReadOnly)fields[key]=type;
            return new(path,version,readOnly?BatchSkip.ReadOnly:BatchSkip.None,values,null,id3?.Version);
        }
        catch(FileNotFoundException){return Skip(BatchSkip.Missing);}
        catch(DirectoryNotFoundException){return Skip(BatchSkip.Missing);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException
            or TagLib.UnsupportedFormatException or ArgumentException or FormatException or OverflowException){
            return Skip(BatchSkip.ReadError,ex.Message);
        }
    }

    static BatchValue Describe(Frame frame,string? text=null)=>new(text??(frame switch{
        TextInformationFrame t=>string.Join(" / ",t.Text),
        CommentsFrame c=>c.Text,
        UnsynchronisedLyricsFrame l=>l.Text,
        _=>""
    }),frame.FrameId.ToString(),frame switch{
        UserTextInformationFrame u=>u.Description,CommentsFrame c=>c.Description,
        UnsynchronisedLyricsFrame l=>l.Description,AttachmentFrame a=>a.Description??"",_=>""
    },frame switch{CommentsFrame c=>c.Language,UnsynchronisedLyricsFrame l=>l.Language,_=>""},frame.Size);
}
