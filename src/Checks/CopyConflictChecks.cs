using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.Undo;

internal partial class Checks
{
    static void CheckCopyConflicts(string temp,string sample)
    {
        string work=Directory.CreateDirectory(Path.Combine(temp,"copy-checks")).FullName;
        string folder=Directory.CreateDirectory(Path.Combine(work,"mål")).FullName;
        string Source(string name){
            string dir=Directory.CreateDirectory(Path.Combine(work,name)).FullName;
            string path=Path.Combine(dir,"Låt.mp3");
            File.Copy(sample,path);
            return path;
        }
        string a=Source("a"),b=Source("b");
        var db=new Library(Path.Combine(work,"index.sqlite"));db.Init();
        foreach(var path in new[]{a,b}){
            string dir=Path.GetDirectoryName(path)!;
            db.AddRoot(dir);
            new Scanner(db).Run(dir,default);
        }
        long node=db.NewCollection("Kopior");
        db.CollectionFiles(node,[a,b],true);
        var export=new LibraryExport(db).Run(node,false,ExportFormat.Copy,folder);
        Check(export.Exported==2 && export.Skipped==0 && export.Conflicts.Single().Target==Path.Combine(folder,"Låt (2).mp3"),
            "Namnkrock i två vanliga källmappar redovisas separat från överhoppade filer");
        var exporter=new LibraryExport(db);
        var named=exporter.CopyNamed(exporter.Rows(node,false).Rows,"Lista",
            MyLibrary.TagFileNames.FileNameTemplate.Parse("%spellista%"),folder);
        Check(named.Conflicts.Single().Target==Path.Combine(folder,"Lista (2).mp3") && named.Skipped==0,
            "Krock i filnamnsmallen ger samma redovisning som platt kopiering");
        var copy=export.Copies[0];
        var history=new UndoHistory(Path.Combine(work,"undo.sqlite"));
        history.Record("copy","Kopiera",[UndoItem.Copy(copy)]);
        long id=history.Next(false)!.Id;
        UndoResult Run(bool redo)=>new UndoHistory(history.File).Run(db,id,null,redo,File.Delete);
        var original=File.ReadAllBytes(copy.Source);
        var replacement=(byte[])original.Clone();
        replacement[^1]^=1;
        Check(Run(false).Done==1,"Ångra tar bort den exporterade filen");
        var stamp=File.GetLastWriteTimeUtc(copy.Source);
        File.WriteAllBytes(copy.Source,replacement);File.SetLastWriteTimeUtc(copy.Source,stamp);
        var failed=Run(true);
        Check(failed.Done==0 && failed.Issues.Single().Reason.Contains("ändrats") && Directory.GetFiles(folder).Length==3,
            "Gör om hoppar över utbytt källa trots samma storlek och tid och lämnar ingen arbetsfil");
        File.WriteAllBytes(copy.Source,original);
        File.WriteAllBytes(copy.Target,replacement);
        var redone=Run(true);
        string actual=Path.Combine(folder,"Låt (3).mp3");
        var log=IssueLog.Write(work,"Gör om",folder,redone.Done,redone.Issues,redone.Conflicts);
        Check(redone.Done==1 && redone.Issues.Count==0 && redone.Conflicts.Single().Target==actual &&
            File.ReadAllText(log!).Contains(actual) && File.ReadAllBytes(actual).SequenceEqual(original) &&
            history.Items(id).Single().NewPath==actual,"Gör om behåller båda filerna och sparar rätt namn i logg och historik");
        stamp=File.GetLastWriteTimeUtc(actual);
        File.WriteAllBytes(actual,replacement);File.SetLastWriteTimeUtc(actual,stamp);
        Check(Run(false).Done==0 && File.Exists(actual),"Ångra lämnar utbytt kopia orörd trots samma storlek och tid");
        File.WriteAllBytes(actual,original);File.SetLastWriteTimeUtc(actual,stamp);
        Check(Run(false).Done==1 && !File.Exists(actual) && File.ReadAllBytes(copy.Target).SequenceEqual(replacement),
            "Nästa Ångra tar bara bort kopian med nytt namn");

        // Simulate the previous schema after the user already undid the copy.
        using(var c=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+history.File)){
            c.Open();
            Library.Exec(c,"ALTER TABLE items DROP COLUMN copy_hash");
        }
        Check(Run(true).Issues.Single().Reason.Contains("kontrollsumma") && !File.Exists(actual),
            "Äldre redan ångrad kopia utan kontrollsumma lämnas orörd");
        history.Record("copy","Äldre kopia",[UndoItem.Copy(export.Copies[1]) with{CopyHash=null}]);
        id=history.Next(false)!.Id;
        Check(Run(false).Done==1 && Run(true).Done==1 && history.Items(id).Single().CopyHash==export.Copies[1].Hash,
            "Äldre befintlig kopia verifieras mot källan och får kontrollsumma");
    }
}
