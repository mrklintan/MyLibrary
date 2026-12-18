using MyLibrary.Data;
using MyLibrary.Shell.Tracks;
using TagLib.Id3v2;
using AudioFile=TagLib.File;

internal partial class Checks
{
    sealed class BatchReporter(Action<BatchProgress> report) : IProgress<BatchProgress>
    {
        public void Report(BatchProgress value)=>report(value);
    }

    static void CheckBatchTags(string temp,string mp3,string aif)
    {
        var settings=new MyLibrary.App.Settings();
        const string gesture="Ctrl+Shift+E";
        Check(ListShortcut.Find(settings,gesture)==ListShortcut.BatchEdit && ListShortcut.Find(settings,"F2")==ListShortcut.Edit,"Batch P01: F2 redigerar cell, Ctrl+Shift+E öppnar batch");
        settings.ListShortcuts["Copy"]=gesture;
        Check(ListShortcut.Find(settings,gesture)==ListShortcut.Copy,"Batch P01: sparad genväg har en ägare");

        var dir=Directory.CreateDirectory(Path.Combine(temp,"batch")).FullName;
        string Copy(string sample,string name){
            string path=Path.Combine(dir,name+Path.GetExtension(sample));
            File.Copy(sample,path);
            return path;
        }
        var paths=new List<string>();
        foreach(string source in new[]{mp3,aif})
        foreach(byte version in new byte[]{3,4}){
            string path=Copy(source,"version"+version);
            paths.Add(path);
            using(var file=AudioFile.Create(path)){
                var tag=(Tag)file.GetTag(TagLib.TagTypes.Id3v2,true);
                tag.Version=version;
                tag.Genres=["House","Funk"];
                tag.AddFrame(new PrivateFrame("owner",new TagLib.ByteVector(new byte[]{4,5})));
                tag.AddFrame(new AttachmentFrame{MimeType="image/jpeg",Data=new TagLib.ByteVector(new byte[]{6,7})});
                TextInformationFrame.Get(tag,"TPUB",true).Text=["Publisher"];
                tag.AddFrame(new UnknownFrame("XBAT",new TagLib.ByteVector(new byte[]{1,2,3})));
                if(paths.Count==4){
                    tag.AddFrame(new UserTextInformationFrame("Artist"){Text=["Egen"]});
                    tag.AddFrame(new UserTextInformationFrame("Extra"){Text=["A"]});
                    tag.AddFrame(new UserTextInformationFrame("Extra"){Text=["B"]});
                }
                file.Save();
            }
            using var reopened=AudioFile.Create(path);
            var read=(Tag)reopened.GetTag(TagLib.TagTypes.Id3v2,false);
            Check(read.Version==version && read.Track==2 && read.TrackCount==12 && read.Disc==2 && read.DiscCount==3
                && read.GetFrames().Any(f=>f.FrameId.ToString()=="XBAT")
                && UserTextInformationFrame.Get(read,"LibraryNote",false).Text.Single()=="behåll",
                $"Batch P01: TXXX, okänd ram och totalantal i ID3v2.{version} {Path.GetExtension(path)}");
        }
        string legacy=Copy(mp3,"legacy");
        // Saving through TagLib can mirror the v1 values into a new v2 tag.
        var bytes=File.ReadAllBytes(legacy);
        using(var file=AudioFile.Create(legacy))
            bytes=bytes[(int)file.InvariantStartPosition..(int)file.InvariantEndPosition];
        var trailer=new byte[128];
        "TAGLegacy"u8.CopyTo(trailer);
        File.WriteAllBytes(legacy,[..bytes,..trailer]);
        using(var file=AudioFile.Create(legacy))
            Check(file.GetTag(TagLib.TagTypes.Id3v1,false)?.Title=="Legacy","Batch P01: ID3v1");

        BatchSelection Load(params string[] files)=>BatchTags.ReadAsync(files).GetAwaiter().GetResult();
        var objects=new[]{Copy(mp3,"objects1"),Copy(aif,"objects2")};
        foreach(var path in objects){
            using var audio=AudioFile.Create(path);
            var tag=(Tag)audio.GetTag(TagLib.TagTypes.Id3v2,true);
            tag.Version=4;
            TextInformationFrame.Get(tag,"TIT1",true).Text=["Warmup"];
            string[] names=path==objects[0]?["Key","Energy","PlatinumNotes","Key",""]:["Energy","Key","PlatinumNotes","Key",""];
            foreach(var name in names)tag.AddFrame(new AttachmentFrame{Type=TagLib.PictureType.NotAPicture,
                MimeType="application/octet-stream",Description=name,Data=new TagLib.ByteVector(new byte[name=="Energy"?17:4])});
            audio.Save();
        }
        var geob=Load(objects);
        var embedded=geob.Fields.Where(f=>f.Field.Key.Frame=="GEOB").ToArray();
        Check(embedded.Length==5 && embedded.All(f=>f.Present==2 && !f.Mixed && f.Field.Type==BatchFieldType.ReadOnly)
            && geob.Files.All(f=>f.Values[new("PlatinumNotes","GEOB")].Description=="PlatinumNotes")
            && !BatchTagPlan.Calculate(geob,[new(new("Key","GEOB"),BatchAction.Clear)]).Valid,
            "GEOB följer beskrivning över filer, är skrivskyddat och räknar bara lika namn");
        Check(geob.Fields.Single(f=>f.Field.Key.Frame=="TIT1").CommonValue=="Warmup","Gruppering visar befintlig text");
        var fallback=Load(legacy).Files.Single();
        Check(fallback.Id3Version==null && fallback.Values[new("Titel")].Text=="Legacy","Batch P02: ID3v1-reserv");
        string broken=Path.Combine(dir,"broken.mp3");
        File.WriteAllBytes(broken,[]);
        string locked=Copy(mp3,"readonly");
        File.SetAttributes(locked,FileAttributes.ReadOnly);
        BatchSelection selection;
        var progress=new List<BatchProgress>();
        try{
            selection=BatchTags.ReadAsync([..paths,paths[0].ToUpperInvariant(),Path.Combine(dir,"skip.wav"),
                Path.Combine(dir,"gone.mp3"),locked,broken],progress:new BatchReporter(progress.Add)).GetAwaiter().GetResult();
        }finally{File.SetAttributes(locked,FileAttributes.Normal);}
        var batch=selection.Files;
        Check(batch.Count==8 && batch.Take(4).Select(f=>f.Path).SequenceEqual(paths)
            && progress.SequenceEqual(Enumerable.Range(1,8).Select(i=>new BatchProgress(i,8))),"Batch P02: unik ordning och förlopp");
        Check(batch.Select(f=>f.Skip).Skip(4).SequenceEqual([BatchSkip.Wave,BatchSkip.Missing,BatchSkip.ReadOnly,BatchSkip.ReadError]),
            "Batch P02: WAV, död länk, skrivskydd och läsfel "+string.Join(",",batch.Select(f=>f.Skip)));
        BatchSummary Field(string name,string id="")=>selection.Fields.Single(f=>f.Field.Key==new BatchKey(name,id));
        Check(Field("Artist").CommonValue=="Alice feat. Bob" && Field("Albumartist").CommonValue==""
            && Field("Artist","TXXX").Mixed && Field("Artist","TXXX").Present==1
            && Field("Energi").CommonValue=="6" && !selection.Fields.Any(f=>f.Field.Key.Name=="ENERGYLEVEL"),
            "Batch P02: gemensamt, tomt, eget fält i sista filen och en Energi");
        Check(Field("Extra","TXXX").Field.Type==BatchFieldType.ReadOnly && batch[3].Values[new("Extra","TXXX",1)].Text=="B"
            && batch[0].Values[new("XBAT","XBAT")].Size==3 && batch[0].Version==FileVersion.Read(paths[0]),
            "Batch P02: skilda dubbla ramar, teknisk storlek och filversion");
        Check(Load(paths[0],legacy).Fields.Single(f=>f.Field.Key.Name=="Titel").Mixed,"Batch P02: olika titlar");
        using var stop=new CancellationTokenSource();
        bool cancelled=false;
        try{BatchTags.ReadAsync(paths,stop.Token,new BatchReporter(_=>stop.Cancel())).GetAwaiter().GetResult();}
        catch(OperationCanceledException){cancelled=true;}
        using(var handle=File.Open(paths[0],FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(cancelled,"Batch P02: avbrott släpper filhandtag");
        CheckBatchPlan(selection);
        CheckBatchWrite(temp,dir,paths);
        var single=new Library(Path.Combine(temp,"loose.sqlite"));single.Init();
        var history=new MyLibrary.Undo.UndoHistory(Path.Combine(temp,"legacy.undo"));
        var convert=BatchTagPlan.Calculate(Load(legacy),[new(new("Titel"),BatchAction.Replace,"New title")]);
        var write=single.WriteBatch(convert,history:history);
        Check(write.Saved.Count==1 && Load(legacy).Files.Single().Values[new("Titel")].Text=="New title",
            "Batch P11: lös fil med ID3v1 "+string.Join(",",write.Failures));
        Check(history.Run(single,history.Next(false)!.Id,null,false,_=>{}).Done==1 &&
            Load(legacy).Files.Single().Values[new("Titel")].Text=="Legacy","Batch P11: ångra lös fil med ID3v1-reserv");
        var many=Enumerable.Range(0,512).Select(i=>Copy(mp3,"bulk"+i)).ToArray();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var large=Load(many);
        Check(large.Files.Count==512 && large.Files.All(f=>f.Skip==BatchSkip.None),$"Batch P11: 512 filer inlästa på {clock.ElapsedMilliseconds} ms");
        using var cancel=new CancellationTokenSource();
        clock.Restart();
        try{BatchTags.ReadAsync(many,cancel.Token,new BatchReporter(p=>{if(p.Completed==10){clock.Restart();cancel.Cancel();}})).GetAwaiter().GetResult();}
        catch(OperationCanceledException){Check(cancel.IsCancellationRequested,$"Batch P11: avbrott efter 10 av 512 på {clock.Elapsed.TotalMilliseconds:F2} ms");}
    }

    static void CheckBatchPlan(BatchSelection selection)
    {
        var sample=selection.Files.First();
        var genre=new BatchKey("Genre");
        var title=new BatchKey("Titel");
        BatchFile WithGenre(string value,int index=0){
            var data=sample.Values.ToDictionary();
            if(value=="")data.Remove(genre);
            else data[genre]=new(value,"TCON");
            return sample with{Path=index+".mp3",Values=data};
        }
        BatchTagPlan Plan(params BatchInput[] inputs)=>BatchTagPlan.Calculate(selection,inputs);
        foreach(var (old,action,input,expected) in new (string,BatchAction,string,string?)[]{
            ("House / Funk",BatchAction.Replace,"Disco / Funk","Disco / Funk"),
            ("Disco / Funk",BatchAction.Prepend," / House","House / Disco / Funk"),
            ("Disco / Funk",BatchAction.Prepend,"House / ","House / Disco / Funk"),
            ("Disco / Funk",BatchAction.Append," / House","Disco / Funk / House"),
            ("",BatchAction.Prepend," / House","House"),
            ("",BatchAction.Append," / House","House"),
            ("AC/DC",BatchAction.Prepend,"DJ - ","DJ - AC/DC"),
            ("Live",BatchAction.Append,"  Mix ","Live  Mix "),
            ("Disco / Funk",BatchAction.Clear,"ignoreras",null)
        }){
            var plan=BatchTagPlan.Calculate(selection with{Files=[WithGenre(old)]},[new(genre,action,input)]);
            var change=plan.Updates.Single().Changes.Single();
            Check(change.After==expected && (change.Before?.Text??"")==old,"Batch P03: "+action+" ["+input+"] → ["+expected+"]");
        }
        var none=Plan(new(title,BatchAction.Clear,Selected:false),new(genre,BatchAction.Replace,""),
            new(new("Artist","TXXX"),BatchAction.Replace),new(new("Spårnummer"),BatchAction.Replace,"02"));
        Check(none.Valid && none.Selected==3 && none.Changed==0 && none.Unchanged==4 && none.Skipped==4,
            "Batch P03: avmarkerad, tom, blandad platshållare och redan samma nummer");
        foreach(var (name,value) in new[]{("Energi","11"),("År","10000"),("BPM","0"),("Spårnummer","13"),
            (BatchTags.Discs,"1"),("Disknummer","-1"),(BatchTags.Tracks,"4294967296")}){
            var plan=Plan(new(title,BatchAction.Replace,"Ny"),new(new(name),BatchAction.Replace,value));
            Check(!plan.Valid && plan.Changed==0 && plan.Problems.ContainsKey(new(name)),"Batch P03: ogiltigt "+name);
        }
        Check(Plan(new(new("Energi"),BatchAction.Replace,"10"),new(new("Spårnummer"),BatchAction.Replace,"13"),
            new(new(BatchTags.Tracks),BatchAction.Replace,"14")).Changed==4,"Batch P03: nummer och totalantal bedöms tillsammans");
        Check(!Plan(new BatchInput(new("BPM"),BatchAction.Append,"2")).Valid &&
            !Plan(new BatchInput(new("Extra","TXXX"),BatchAction.Clear)).Valid,"Batch P03: skydd för tal och dubbla ramar");
        var own=Plan(new BatchInput(new("Artist","TXXX"),BatchAction.Replace,"Egen"));
        Check(own.Changed==3 && own.Updates.All(u=>u.Changes.Single().Before==null),"Batch P03: eget fält saknas i tre filer");
        var files=Enumerable.Range(0,126).Select(i=>WithGenre(i<98?"Funk":"House",i)).ToList();
        files.AddRange(selection.Files.Skip(4).Take(2));
        var batch=BatchTagPlan.Calculate(selection with{Files=files},[new(genre,BatchAction.Replace,"House")]);
        Check(batch.Valid && batch.Selected==1 && batch.Changed==98 && batch.Unchanged==28 && batch.Skipped==2,
            "Batch P03: 128 filer, 98 ändras, 28 oförändrade, 2 hoppas över");
        var two=BatchTagPlan.Calculate(selection with{Files=files},[new(genre,BatchAction.Replace,"House"),new(title,BatchAction.Append,"!")]);
        Check(two.Changed==126 && two.Updates.Count(u=>u.Changes.Count==2)==98 && files[0].Values[genre].Text=="Funk",
            "Batch P03: två fält räknas en gång per fil och lämnar ursprunget orört");
    }
}
