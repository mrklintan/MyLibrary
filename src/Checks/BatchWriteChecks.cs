using MyLibrary.Data;
using MyLibrary.Scanning;
using TagLib.Id3v2;

internal partial class Checks
{
    static void CheckBatchWrite(string temp,string dir,List<string> paths)
    {
        var db=new Library(Path.Combine(temp,"batch.sqlite"));db.Init();
        db.AddRoot(dir);
        new Scanner(db).Run(dir,default);
        BatchTagPlan Plan(params BatchInput[] inputs)=>BatchTagPlan.Calculate(BatchTags.ReadAsync(paths).Result,inputs);
        static byte[] Sound(string path){
            var bytes=File.ReadAllBytes(path);
            if(path.EndsWith(".aif")){
                int start=bytes.AsSpan().IndexOf("SSND"u8)+8;
                return bytes[start..(start+System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(start-4)))];
            }
            using var audio=TagLib.File.Create(path);
            return bytes[(int)audio.InvariantStartPosition..(int)audio.InvariantEndPosition];
        }
        var sound=paths.Select(Sound).ToArray();
        foreach(var (action,value,expected) in new (BatchAction,string,string)[]{
            (BatchAction.Replace,"Disco / Funk","Disco / Funk"),
            (BatchAction.Prepend," / House","House / Disco / Funk"),
            (BatchAction.Replace,"Disco / Funk","Disco / Funk"),
            (BatchAction.Prepend,"House / ","House / Disco / Funk"),
            (BatchAction.Replace,"Disco / Funk","Disco / Funk"),
            (BatchAction.Append," / House","Disco / Funk / House"),
            (BatchAction.Clear,"",""),(BatchAction.Prepend," / House","House"),
            (BatchAction.Clear,"",""),(BatchAction.Append," / House","House"),(BatchAction.Replace,"AC/DC","AC/DC")}){
            var result=db.WriteBatch(Plan(new BatchInput(new("Genre"),action,value),new(new("Spårnummer"),BatchAction.Replace,"3"),
                new(new("Disknummer"),BatchAction.Replace,"1")));
            Check(result.Saved.Count==4,"Batch P04: "+string.Join(",",result.Failures));
            using var c=db.Open();
            using var query=Library.Command(c,"SELECT count(*) FROM songs WHERE genre=$p0 AND track='3' AND disc='1' AND track_count=12 AND disc_count=3",expected);
            Check((long)query.ExecuteScalar()!>=4,"Batch P04: index "+expected);
            foreach(string path in paths){
                using var audio=TagLib.File.Create(path);
                var tag=(Tag)audio.GetTag(TagLib.TagTypes.Id3v2,false);
                Check(tag.Genres.SequenceEqual(expected==""?[]:expected.Split(" / ")) && tag.GetFrames().Any(f=>f.FrameId.ToString()=="XBAT")
                    && sound[paths.IndexOf(path)].SequenceEqual(Sound(path)),"Batch P04: ljud, antal och ordning "+path);
            }
        }
        foreach(var (action,value,expected) in new (BatchAction,string,string?)[]{
            (BatchAction.Replace,"A","A"),(BatchAction.Prepend,"B","BA"),(BatchAction.Append,"C","BAC"),(BatchAction.Clear,"",null)}){
            var custom=db.WriteBatch(Plan(new BatchInput(new("Artist","TXXX"),action,value)));
            Check(custom.Saved.Count==4,"Batch P05: egen Artist "+string.Join(",",custom.Failures));
            foreach(string path in paths){
                using var audio=TagLib.File.Create(path);
                var tag=(Tag)audio.GetTag(TagLib.TagTypes.Id3v2,false);
                using var c=db.Open();
                using var query=Library.Command(c,"SELECT stamp FROM songs WHERE path=$p0",path);
                Check((long)query.ExecuteScalar()! ==FileVersion.Read(path).Stamp &&
                    UserTextInformationFrame.Get(tag,"Artist",false)?.Text.Single()==expected && tag.Performers.Single()=="Alice feat. Bob" &&
                    tag.Pictures.Single().Data[0]==6 && tag.GetFrames<PrivateFrame>().Single().PrivateData[0]==4 &&
                    tag.GetFrames<UserTextInformationFrame>().Count(f=>f.Description=="Extra")== (path==paths[3]?2:0),
                    "Batch P05: ramidentitet, APIC, PRIV och filversion");
            }
        }
        Check(db.WriteBatch(Plan(new BatchInput(new("TPUB","TPUB"),BatchAction.Replace,"Label"),
            new(new("Energi"),BatchAction.Replace,"5"))).Saved.Count==4,"Batch P05: förlag och energi");
        var history=new MyLibrary.Undo.UndoHistory(Path.Combine(temp,"batch.undo"));
        var selection=BatchTags.ReadAsync(paths).Result;
        var added=new BatchKey("New","TXXX");
        var plan=BatchTagPlan.Calculate(selection with{Fields=[..selection.Fields,new(new(added,BatchFieldType.Text),"",0)]},
            [new(added,BatchAction.Replace,"New text"),new(new("LibraryNote","TXXX"),BatchAction.Clear),
             new(new("Genre"),BatchAction.Replace,"House / Funk"),new(new("Spårnummer"),BatchAction.Clear)]);
        var saved=db.WriteBatch(plan,history:history);
        Check(saved.Saved.Count==4 && history.Steps().Count==1,"Batch P06: gemensamt steg "+string.Join(",",saved.Failures));
        foreach(bool redo in new[]{false,true}){
            history=new(history.File);
            var report=history.Run(db,history.Next(redo)!.Id,null,redo,_=>{});
            Check(report.Done==4,"Batch P06: omstart "+string.Join(",",report.Issues));
            foreach(var file in BatchTags.ReadAsync(paths).Result.Files)
                Check(file.Values.ContainsKey(added)==redo && file.Values.ContainsKey(new("LibraryNote","TXXX"))!=redo &&
                    file.Values[new("Genre")].Text==(redo?"House / Funk":"AC/DC") && file.Values[new("Totalt antal spår")].Text=="12",
                    "Batch P06: återställning av flervärden och egna ramar");
            db.WriteBatch(Plan(),history:history);
        }
        var stale=Plan(new BatchInput(new("Titel"),BatchAction.Replace,"Test"));
        File.SetLastWriteTimeUtc(paths[0],DateTime.UtcNow.AddMinutes(-1));
        var original=File.ReadAllBytes(paths[2]);
        using(var c=db.Open()){
            Library.Exec(c,$"CREATE TRIGGER fail BEFORE UPDATE ON songs WHEN OLD.path='{paths[2].Replace("'","''")}' BEGIN SELECT RAISE(ABORT,'test'); END");
            using var locked=File.Open(paths[1],FileMode.Open,FileAccess.ReadWrite,FileShare.None);
            var result=db.WriteBatch(stale,history:history);
            Check(history.Items(history.Next(false)!.Id).Count==1,"Batch P06: bara lyckade filer");
            Check(result.Saved.SequenceEqual([paths[3]]) && result.Failures.Count==3 && original.SequenceEqual(File.ReadAllBytes(paths[2])),
                "Batch P04: extern ändring, lås och SQLite-fel "+string.Join(",",result.Failures));
            Library.Exec(c,"DROP TRIGGER fail");
        }
        File.SetLastWriteTimeUtc(paths[3],DateTime.UtcNow.AddMinutes(-2));
        Check(history.Run(db,history.Next(false)!.Id,null,false,_=>{}).Issues.Count==1,"Batch P06: skydda extern ändring");
        new Scanner(db).Run(dir,default);
    }
}
