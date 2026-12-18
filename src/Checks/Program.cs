using SW = System.Windows;
using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.Search;
using MyLibrary.App;
using MyLibrary.Audio;
using MyLibrary.Undo;
using MyLibrary.Shell.Workspace;

internal partial class Checks
{
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine(label); }
    static void UndoCell(Library db,string temp,string source,CellChange change)
    {
        var history=new UndoHistory(Path.Combine(temp,"cells-undo.sqlite"));
        history.Record("cell","Cell",[UndoItem.From(source,change)]);
        var result=history.Run(db,history.Next(false)!.Id,null,false,_=>throw new InvalidOperationException());
        if(result.Done!=1)throw new Exception("Ångra cell: "+result.Issues.FirstOrDefault()?.Reason);
    }
    // Every recorded kind is undone and redone through the history: new folder, move, folder rename and copy. Recycle needs
    // the real Recycle Bin and is left to manual checks. Pruning keeps the newest step.
    static void CheckUndoKinds(Library db,string temp,string file)
    {
        var history=new UndoHistory(Path.Combine(temp,"kinds-undo.sqlite"));
        string folder=Path.GetDirectoryName(file)!,dir=Path.Combine(folder,"Ny mapp"),moved=Path.Combine(dir,Path.GetFileName(file));
        string renamedDir=Path.Combine(folder,"Bytt mapp"),copy=Path.Combine(folder,"Kopia.mp3");
        UndoResult Step(bool redo)=>history.Run(db,history.Next(redo)!.Id,null,redo,File.Delete);
        Directory.CreateDirectory(dir);
        history.Record(UndoItem.DirKind,"Ny mapp",[UndoItem.Dir(dir)]);
        history.Record(UndoItem.MoveKind,"Flytta",[UndoItem.Move(file,db.MoveFile(file,moved),FileVersion.Read(moved))]);
        history.Record(UndoItem.FolderKind,"Byt mappnamn",[UndoItem.Folder(dir,db.Rename(dir,"Bytt mapp",true))]);
        string inRenamed=Path.Combine(renamedDir,Path.GetFileName(file));
        var copied=new LibraryExport(db).CopyVerified(inRenamed,folder,Path.GetFileName(copy));
        history.Record(UndoItem.CopyKind,"Kopiera",[UndoItem.Copy(copied)]);
        Check(Step(false).Done==1 && !File.Exists(copy) && Step(false).Done==1 && Directory.Exists(dir) && Step(false).Done==1 &&
            File.Exists(file) && Step(false).Done==1 && !Directory.Exists(dir) && history.Next(false)==null,
            "Ångra återställer ny mapp, flytt, mappnamn och kopia i omvänd ordning");
        Check(Step(true).Done==1 && Directory.Exists(dir) && Step(true).Done==1 && File.Exists(moved) && Step(true).Done==1 &&
            File.Exists(inRenamed) && Step(true).Done==1 && File.Exists(copy) && history.Next(true)==null,
            "Gör om upprepar samma steg i ursprunglig ordning");
        while(history.Next(false)!=null)Check(Step(false).Done==1,"Ångra efter Gör om");
        Check(File.Exists(file) && !Directory.Exists(dir) && !Directory.Exists(renamedDir) && db.Query(folder,false,[]).Rows.Cast<System.Data.DataRow>().Any(r=>Equals(r["Sökväg"],file)),
            "Filen och indexet är tillbaka efter alla ångringar");
        Check(history.Prune(0,1000) && history.Steps().Count==1,"Rensning efter ålder behåller det senaste steget");
        history.Clear();
        Check(history.Steps().Count==0,"Töm historik tar bort alla steg");
        CheckCopyConflicts(temp,file);
    }
    // F1: a file that fails is reported per file and stays not undone, while the rest of the step is undone. A failure
    // writing the history itself is not a per-file issue and must reach the caller.
    static void CheckUndoIssues(Library db,string temp,string mp3,string aif)
    {
        var history=new UndoHistory(Path.Combine(temp,"issues-undo.sqlite"));
        string bad=Path.Combine(temp,"Trasig.mp3");
        File.WriteAllBytes(bad,new byte[4096]);
        long Partial(UndoItem failing,string good,string kind,Action? arrange=null)
        {
            var edit=db.EditCell(good,"Titel","Sommarnatt","Felprov");
            history.Record("cell","Prov",[failing,UndoItem.From(good,edit)]);
            arrange?.Invoke();
            var step=history.Next(false)!;
            var result=history.Run(db,step.Id,null,false,File.Delete);
            var items=history.Items(step.Id);
            string? log=IssueLog.Write(temp,"Ångra",step.Title,result.Done,result.Issues);
            using(var f=TagLib.File.Create(good))
                Check(result.Done==1 && result.Issues.Count==1 && result.Issues[0].Source==failing.NewPath && f.Tag.Title=="Sommarnatt"
                    && items.Single(i=>i.NewPath==failing.NewPath).Undone==false && items.Single(i=>i.NewPath==good).Undone
                    && history.Steps().Single(s=>s.Id==step.Id).Status=="Delvis ångrad" && log!=null && File.ReadAllText(log).Contains(failing.NewPath),
                    $"Ångra loggar {kind} per fil och ångrar nästa fil");
            return step.Id;
        }
        Partial(UndoItem.Tag(bad,"Titel","","Trasig",FileVersion.Read(bad)),mp3,"trasig ljudfil");
        var locked=db.EditCell(aif,"Titel","Sommarnatt","Dbprov");
        long dbStep=Partial(UndoItem.From(aif,locked),mp3,"databasfel",
            ()=>{using var c=db.Open();Library.Exec(c,$"CREATE TRIGGER fail_aif BEFORE UPDATE ON songs WHEN OLD.path='{aif.Replace("'","''")}' BEGIN SELECT RAISE(ABORT,'låst rad'); END");});
        using(var f=TagLib.File.Create(aif))Check(f.Tag.Title=="Dbprov","Databasfel lämnar filen orörd");
        using(var c=db.Open())Library.Exec(c,"DROP TRIGGER fail_aif");
        var retry=history.Run(db,dbStep,null,false,File.Delete);
        using(var f=TagLib.File.Create(aif))Check(retry.Done==1 && retry.Issues.Count==0 && f.Tag.Title=="Sommarnatt","Ångra igen tar den återstående filen");
        var edit=db.EditCell(mp3,"Titel","Sommarnatt","Historikprov");
        history.Record("cell","Prov",[UndoItem.From(mp3,edit)]);
        using(var c=new Microsoft.Data.Sqlite.SqliteConnection("Data Source="+history.File)){
            c.Open();Library.Exec(c,"CREATE TRIGGER fail_items BEFORE UPDATE ON items BEGIN SELECT RAISE(ABORT,'historiken är låst'); END");}
        try{history.Run(db,history.Next(false)!.Id,null,false,File.Delete);throw new Exception("Fel i ångerhistoriken sväljs");}
        catch(Microsoft.Data.Sqlite.SqliteException){Console.WriteLine("Fel i ångerhistoriken når anroparen");}
        File.Delete(bad);
    }
    static IPreviewAudio CreateAudio() => new BassAudio();
    // Hosts the workspace like the WPF shell: the list in a window that owns the dialogs and closes the workspace with it.
    sealed class WorkspaceHost : IDisposable
    {
        public readonly LibraryWorkspace Workspace;
        readonly SW.Window window;
        bool closed;
        public WorkspaceHost(Library db,string settings)
        {
            Workspace=new LibraryWorkspace(db,new Scanner(db),new LibraryExport(db),CreateAudio,settings);
            window=new SW.Window{Title="MyLibrary",Width=1100,Height=700,Content=Workspace.List,
                WindowStartupLocation=SW.WindowStartupLocation.CenterScreen,ShowActivated=false};
            window.Closing+=(_,e)=>e.Cancel=!Workspace.TryClose();
            window.Closed+=(_,_)=>closed=true;
            window.Show();
            Workspace.SetOwner(window);
            Workspace.Start();
            PumpDispatcher();
        }
        public nint Handle=>new SW.Interop.WindowInteropHelper(window).Handle;
        public void Close(){if(!closed)window.Close();}
        public void Dispose(){Close();Workspace.Dispose();}
    }
    static IEnumerable<FolderEntry> AllFolders(IEnumerable<FolderEntry> entries)=>entries.SelectMany(entry=>AllFolders(entry.Children).Prepend(entry));
    static FolderEntry Folder(LibraryWorkspace workspace,string name)=>AllFolders(workspace.Folders).Single(entry=>entry.Name==name);
    // The chain from Alla Bibliotek down to the node with the key.
    static FolderEntry[] FolderPath(LibraryWorkspace workspace,string key)
    {
        static FolderEntry[]? Find(FolderEntry entry,string key)=>string.Equals(entry.Key,key,StringComparison.OrdinalIgnoreCase) ? [entry] :
            entry.Children.Select(child=>Find(child,key)).FirstOrDefault(path=>path!=null) is {} path ? [entry,..path] : null;
        return Find(workspace.Folders.Single(),key)??throw new InvalidOperationException("Mappen finns inte i trädet: "+key);
    }
    static FolderEntry SelectedEntry(LibraryWorkspace workspace)=>FolderPath(workspace,workspace.SelectedFolder)[^1];
    static FolderEntry? SelectedParent(LibraryWorkspace workspace)=>FolderPath(workspace,workspace.SelectedFolder) is {Length:>1} path ? path[^2] : null;
    const System.Reflection.BindingFlags Private=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
    static object? Invoke(LibraryWorkspace workspace,string method,params object?[]? args)=>typeof(LibraryWorkspace).GetMethod(method,Private)!.Invoke(workspace,args);
    static T Field<T>(LibraryWorkspace workspace,string name)=>(T)typeof(LibraryWorkspace).GetField(name,Private)!.GetValue(workspace)!;
    [STAThread]
    static int Main(string[] args)
    {
        MyLibrary.Shell.Theme.DisabledControls.Register();
        if(args is ["--wpf-dock",var directory,var language])
            return CheckDockStartup(directory,language);
        if(args is ["--wpf-shell",var fixture,var sample])
        {
            try { CheckWpfShell(fixture,sample);return 0; }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
        string[] groups = ["shell", "media", "index", "views", "pause", "tags", "genres", "search", "files", "duplicates", "main", "navigation", "collections", "export", "djset"];
        if (args.Length == 0 || args.SequenceEqual(["--list"])) {
            Console.WriteLine("Testgrupper: " + string.Join(", ", groups) + ". Hela C#-sviten: --all");
            return 0;
        }
        bool all = args.SequenceEqual(["--all"]);
        if (!all && args.Except(groups).Any()) {
            Console.Error.WriteLine("Okänd testgrupp. Visa alternativen med --list.");
            return 2;
        }
        bool Run(string group) => all || args.Contains(group);
        MyLibrary.Shell.UiText.Current.Apply("sv");
        // Checks pumps multiple independent windows with the WPF dispatcher instead of a long-lived Application.Run loop.
        SynchronizationContext.SetSynchronizationContext(new SW.Threading.DispatcherSynchronizationContext());
        var temp = Directory.CreateTempSubdirectory("MyLibrary-check-").FullName;
        try
        {
            if (Run("shell")) {
                var shellPath=typeof(LibraryWorkspace).Assembly.GetType("MyLibrary.App.ShellFile")!.GetMethod("ForOpen",
                    System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
                var deep=temp;
                while(deep.Length<244)deep=Path.Combine(deep,"Maxi Dance XXL (The Long Versions) Vol. 02");
                Directory.CreateDirectory(deep);
                string leaf="05. Captain Hollywood Project - Love And Pain (Maxi Mix).wav";
                var longFile=Path.Combine(deep,leaf);
                File.WriteAllText(longFile,"Samma fil");
                var resolved=(string)shellPath.Invoke(null,[longFile])!;
                Check(Path.GetFileName(resolved)==leaf && File.ReadAllText(resolved)=="Samma fil","Lång sökväg behåller filens fullständiga namn");
                VerifyExplorerNames(deep,leaf);
                var normal=Path.Combine(temp,leaf);
                Check((string)shellPath.Invoke(null,[normal])! ==normal,"Vanlig sökväg oförändrad vid skalöppning");
            }
            if (args.SequenceEqual(["shell"])) return 0;
            var root = Directory.CreateDirectory(Path.Combine(temp, "Music")).FullName;
            var child = Directory.CreateDirectory(Path.Combine(root, "Sub")).FullName;
            var mp3 = Path.Combine(root, "Alpha.mp3"); var aif = Path.Combine(child, "Bravo.aif");
            var frame = new byte[417]; new byte[] { 0xff, 0xfb, 0x90, 0 }.CopyTo(frame, 0); File.WriteAllBytes(mp3, Enumerable.Range(0, 100).SelectMany(_ => frame).ToArray());
            // Two seconds of mono 16-bit PCM at 8 kHz, with a standard 54-byte AIFF header.
            var pcm=new byte[54+32000];
            Convert.FromHexString("464F524D00007D2E41494646434F4D4D00000012000100003E800010400BFA0000000000000053534E4400007D080000000000000000").CopyTo(pcm,0);
            File.WriteAllBytes(aif,pcm);
            foreach (var p in new[] { mp3, aif }) { using var f = TagLib.File.Create(p); var t = f.GetTag(TagLib.TagTypes.Id3v2, true); t.Performers = ["Alice feat. Bob"]; t.Title = "Sommarnatt"; t.Album = "Skiva"; t.Year = 2026; t.Comment = "Kväll";
                var id3=(TagLib.Id3v2.Tag)t;
                id3.Track=2;id3.TrackCount=12;id3.Disc=2;id3.DiscCount=3;
                id3.SetTextFrame("TKEY","08A");
                TagLib.Id3v2.UserTextInformationFrame.Get(id3,"ENERGYLEVEL",true).Text=["6"];
                TagLib.Id3v2.UserTextInformationFrame.Get(id3,"LibraryNote",true).Text=["behåll"];
                f.Save(); }
            if (Run("tags")) CheckBatchTags(temp,mp3,aif);
            if (Run("main")) CheckSettingsFile(temp);
            if (Run("main") || Run("navigation")) RunWpfShellChecks(temp,mp3);
            if (Run("djset")) CheckDjSet(temp,mp3);
            if (Run("export")) { CheckExport(temp,mp3); CheckTagFileNames(temp,mp3); CheckTagFileRuns(temp,mp3); }
            if (Run("genres")) CheckGenres(temp,mp3,aif);
            if (Run("collections")) CheckCollectionDrag(temp,mp3);
            if (Run("navigation")) { CheckNavigation(temp,mp3); CheckNestedNavigation(temp,mp3); }
            if (Run("media")) CheckWaveAndCleanup(temp,mp3,aif,pcm);
            if (args.All(g=>g is "shell" or "media" or "navigation" or "collections" or "export" or "genres" or "djset")) { CheckNoPopups("efter körningen"); return 0; }
            File.Copy(aif, Path.Combine(root, "ignored.aiff")); File.Copy(mp3, Path.Combine(root, "ignored.flac"));
            var db = new Library(Path.Combine(temp, "test.sqlite")); db.Init(); using (var c = db.Open()) Library.Exec(c, "INSERT INTO roots VALUES($p0)", root);
            var scanner = new Scanner(db); var res = scanner.Run(child, default);
            Check(res.Errors == 0 && res.Changed == 2, "ID3v2 från MP3 och AIF, endast önskade filändelser: " + res.LastError);
            if (Run("index")) {
                var media=db.Query(Library.BuildQuery("",true,[],media:true));
                Check(media.Columns["Längd"]!.DataType==typeof(long) && media.Columns["Storlek"]!.DataType==typeof(long)
                    && media.Select("Filnamn='Alpha.mp3'")[0]["Längd"] is long seconds && seconds>=2
                    && Equals(media.Select("Filnamn='Bravo.aif'")[0]["Längd"],2L)
                    && Equals(media.Select("Filnamn='Alpha.mp3'")[0]["Storlek"],new FileInfo(mp3).Length),"Avläst speltid och byte som numeriska värden");
                // Recreate the schema of a previously indexed library without touching file timestamps.
                using(var c=db.Open())Library.Exec(c,"DROP TRIGGER remember_missing_track; ALTER TABLE songs DROP COLUMN musical_key; ALTER TABLE songs DROP COLUMN energy; ALTER TABLE songs DROP COLUMN duration; ALTER TABLE songs DROP COLUMN disc; ALTER TABLE songs DROP COLUMN track_count; ALTER TABLE songs DROP COLUMN disc_count;");
                Check(db.Query(root,true,[]).Rows.Count==2,"Äldre index kan sökas före migrering");
                db.Init();db.Init();
                Check(scanner.Run(root,default).Changed==2 && scanner.Run(root,default).Changed==0,"Befintliga filer indexeras om en gång för DJ-taggar");
                Check(db.Query(root,true,[new("Key","Är exakt","08A","OCH"),new("Energi","Är exakt","6","OCH")]).Rows.Count==2,"Båda filformatens DJ-taggar är sökbara");
            }
            if(Run("tags")){
                Check(db.Query(root,true,[new("Disknummer","Större än","1","OCH")]).Rows.Count==2,"Disknummer sökbart");
                foreach(var path in new[]{mp3,aif}){
                    db.SetIndexedTags(path,[("Spårnummer","01","2"),("Disknummer","1","2")]);
                    db.SetIndexedTag(path,"Disknummer","2");
                    using var audio=TagLib.File.Create(path);
                    var tag=audio.GetTag(TagLib.TagTypes.Id3v2,false);
                    Check(tag.Track==1 && tag.TrackCount==12 && tag.Disc==2 && tag.DiscCount==3,"Spår och disk bevarar totalantal i "+path);
                }
            }
            if (Run("views")) {
                Check(!Library.CanFindDuplicates([]) && !Library.CanFindDuplicates(["Artist"]) && !Library.CanFindDuplicates(["Artist","Artist"])
                    && Library.CanFindDuplicates(["Artist","Titel"]) && Library.FileCriteria.Keys.All(f=>Library.CanFindDuplicates([f])),"Validering av filfält och ID3-fält");
                var duplicates=db.SaveDuplicates(["Artist","Titel"]);
                var grouped=db.Query(Library.BuildQuery("",true,[],viewId:duplicates,groups:true));
                Check(grouped.Rows.Count==2 && grouped.Rows.Cast<System.Data.DataRow>().All(r=>Equals(r["Dublettgrupp"],1L)),"Dublettgrupp med två filer");
                var scoped=db.SaveSearch(Library.BuildQuery(child,false,[new("Titel","Är exakt","Sommarnatt","OCH")],viewId:duplicates));
                db.RenameView(scoped,"Mitt urval");
                var second=db.SaveDuplicates(["Filnamn"]);
                var views=new Library(Path.Combine(temp,"test.sqlite")).Views();
                Check(views.Single(v=>v.Id==scoped) is { Name:"Mitt urval" } saved && saved.Dirs.SequenceEqual([child])
                    && views.Single(v=>v.Id==second).Name.EndsWith("(2)") && db.Query(Library.BuildQuery("",true,[],viewId:second)).Rows.Count==0,"Sparat mappurval, tom träfflista, unika namn och beständigt namnbyte");
                foreach(var dateField in new[]{"Skapandedatum","Ändringsdatum","Längd","Mappsökväg","Läsfel"})db.SaveDuplicates([dateField]);
            }
            if (Run("pause")) {
                using(var cancel=new CancellationTokenSource()){
                    ScanCheckpoint? paused=null;
                    try{scanner.Run(root,cancel.Token,p=>{if(p==child)cancel.Cancel();},interrupted:cp=>paused=cp);}catch(OperationCanceledException){}
                    var seen=new List<string>();
                    Check(paused!=null && paused.Visited.Contains(root),"Paus sparar färdigbehandlad rot");
                    new Scanner(db).Run("",default,seen.Add,resume:paused);
                    Check(seen.SequenceEqual([child]),"Återuppta fortsätter i avbruten undermapp");
                }
            }
            if (Run("tags")) {
                foreach(var path in new[]{mp3,aif})
                {
                    db.EditCell(path,"Key","08A","C#");
                    var energy=db.EditCell(path,"Energi","6","10");
                    using(var f=TagLib.File.Create(path)){
                        var tag=(TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false);
                        var energyFrame=tag.GetFrames<TagLib.Id3v2.UserTextInformationFrame>().Single(x=>x.Description.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase));
                        Check(tag.GetTextAsString("TKEY")=="C#" && energyFrame.Text.Single()=="10" && energyFrame.Description=="ENERGYLEVEL"
                           && tag.Comment=="Kväll" && TagLib.Id3v2.UserTextInformationFrame.Get(tag,"LibraryNote",false).Text.Single()=="behåll","Sparade ID3-ramar och bevarade övriga taggar "+Path.GetExtension(path));
                    }
                    Check(db.Query(root,true,[new("Key","Är exakt","C","OCH")]).Rows.Count==0 && db.Query(root,true,[new("Key","Är exakt","c#","OCH")]).Rows.Count==1,"Exakt tonart skiljer C från C#");
                    UndoCell(db,temp,path,energy);
                    db.EditCell(path,"Energi","6","");
                    using(var f=TagLib.File.Create(path))Check(!((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false)).GetFrames<TagLib.Id3v2.UserTextInformationFrame>().Any(x=>x.Description.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase)),"Töm energiramen");
                    db.EditCell(path,"Energi","","7");
                    using(var f=TagLib.File.Create(path))Check(TagLib.Id3v2.UserTextInformationFrame.Get((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false),"EnergyLevel",false).Text.Single()=="7","Skapa energiram");
                    var clearKey=db.EditCell(path,"Key","C#","");
                    UndoCell(db,temp,path,clearKey);
                    db.EditCell(path,"Key","C#","08A");
                }
            }
            if (Run("search")) {
                CheckSearchApi();
                CheckFileRules(temp);
                Check(db.Query(root, false, []).Rows.Count == 1 && db.Query(root, true, []).Rows.Count == 2, "Mapp och undermappar");
                foreach (var sep in new[] { "feat", "feat.", "ft", "ft.", "x", "&" }) Check(db.Query(root, true, [new("Alla vanliga", "Innehåller", "Bob " + sep + " Alice", "OCH")]).Rows.Count == 2, "Artistsökning " + sep);
                Check(db.Query(root, true, [new("År", "Är exakt", "2026", "OCH"), new("Kommentar", "Innehåller", "kväll", "OCH")]).Rows.Count == 2, "Avancerad sökning");
            }
            if (Run("tags")) {
                foreach (string path in new[] {mp3,aif})
                {
                    byte[] original=File.ReadAllBytes(path);
                    var edit=db.EditCell(path,"Titel","Sommarnatt","Dansgolv");
                    using (var file=TagLib.File.Create(path))
                        Check(file.Tag.Title=="Dansgolv" && file.Tag.Album=="Skiva","Tagg sparad i "+Path.GetExtension(path));
                    Check(db.Query(root,true,[new("Alla vanliga","Innehåller","dansgolv","OCH")]).Rows.Count==1,"Sökindex efter cellredigering");
                    UndoCell(db,temp,path,edit);
                    Check(original.SequenceEqual(File.ReadAllBytes(path)) && db.Query(root,true,[new("Titel","Är exakt","Sommarnatt","OCH")]).Rows.Count==2,"Ångra återställer fil och index");
                }
                CheckUndoIssues(db,temp,mp3,aif);
            }
            var outside=Directory.CreateDirectory(Path.Combine(temp,"Utanför")).FullName;
            string renamed=mp3;
            if (Run("files")) {
                try{db.EditCell(mp3,"Sökväg",root,Path.Combine(temp,"saknad"));throw new Exception("Ogiltig mapp accepterad");}catch(DirectoryNotFoundException){}
                File.Copy(mp3,Path.Combine(child,"Alpha.mp3"));
                try{db.EditCell(mp3,"Sökväg",root,child);throw new Exception("Kollision accepterad");}catch(IOException){}
                Check(File.Exists(mp3) && db.Query(root,false,[]).Rows.Count==1,"Misslyckad flytt lämnar original och index kvar");
                File.Delete(Path.Combine(child,"Alpha.mp3"));
                foreach(var dest in new[]{child,outside}){
                    var move=db.EditCell(mp3,"Sökväg",root,dest);
                    Check(File.Exists(move.Path) && !File.Exists(mp3) && db.Query(root,false,[]).Rows.Count==0,"Sökväg flyttar till befintlig mapp");
                    UndoCell(db,temp,mp3,move);
                    Check(File.Exists(mp3) && db.Query(root,false,[]).Rows.Count==1,"Ångrad flytt återställer fil och index");
                }
                var firstCollection=db.NewCollection("Första biblioteket");
                var secondCollection=db.NewCollection("Spellista",db.NewCollection("Andra biblioteket"));
                foreach(var id in new[]{firstCollection,secondCollection})db.CollectionFiles(id,[mp3],true);
                var savedFile=db.SaveSearch(Library.BuildQuery(root,false,[]));
                var savedGroup=db.SaveDuplicates(["Artist","Titel"]);
                void CheckRenamedLinks(string path) {
                    scanner.Run(root,default);
                    var reopened=new Library(Path.Combine(temp,"test.sqlite"));
                    var queries=new[]{
                        Library.BuildQuery("",true,[],collection:firstCollection),
                        Library.BuildQuery("",true,[],collection:secondCollection),
                        Library.BuildQuery("",true,[],viewId:savedFile)
                    };
                    foreach(var query in queries){
                        var tracks=reopened.Query(query);
                        Check(tracks.Rows.Count==1 && Equals(tracks.Rows[0]["Sökväg"],path),"Beständig fillänk till "+Path.GetFileName(path));
                    }
                    Check(reopened.DuplicateGroup(savedGroup,1).Select(f=>f.Path).Order().SequenceEqual(new[]{path,aif}.Order()),"Dublettgruppen följer filen");
                }
                {var edit=db.EditCell(mp3,"Filnamn","Alpha.mp3","Annat namn.mp3");
                    Check(File.Exists(edit.Path) && !File.Exists(mp3),"Filnamnscell döper om filen");
                    CheckRenamedLinks(edit.Path);
                    UndoCell(db,temp,mp3,edit);
                    Check(File.Exists(mp3) && !File.Exists(edit.Path),"Ångra filnamnscell");
                    CheckRenamedLinks(mp3);
                }
                Check(scanner.Run(root, default).Changed == 0, "Oförändrade filer hoppas över"); File.Move(mp3, Path.Combine(root, "Nytt.mp3"));
                using (var f = TagLib.File.Create(aif)) { f.GetTag(TagLib.TagTypes.Id3v2, true).Title = "Ny titel"; f.Save(); }
                File.SetLastWriteTimeUtc(aif, DateTime.UtcNow.AddSeconds(2));
                scanner.Run(root, default); Check(db.Query(root, true, [new("Titel", "Är exakt", "Ny titel", "OCH")]).Rows.Count == 1, "Ändrad AIF-tagg");
                Check(db.Query(root, true, []).Rows.Count == 2 && db.Query(root, true, [new("Filnamn", "Innehåller", "Alpha", "OCH")]).Rows.Count == 0, "Externt namnbyte städar gammal rad");
                renamed=db.Rename(Path.Combine(root,"Nytt.mp3"),"Namn med å.mp3",false);
                Check(File.Exists(renamed) && db.Query(root,true,[new("Alla vanliga","Innehåller","namn med å","OCH")]).Rows.Count==1,"Filnamn och sökindex uppdateras vid namnbyte");
                using(var c=db.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",child);
                child=db.Rename(child,"Sub ändrad",true);
                Check(db.Paths("roots").Contains(child) && db.Paths("folders").Contains(child) && (string)db.Query(child,false,[]).Rows[0]["Sökväg"]==Path.Combine(child,"Bravo.aif"),"Mappbyte uppdaterar underliggande sökvägar och biblioteksrötter");
                try{db.Rename(root,"..",true);throw new Exception("Ogiltigt namn accepterades");} catch(IOException){}
                try{db.Rename(renamed,"ignored.mp3",false);renamed=Path.Combine(root,"ignored.mp3");File.Copy(renamed,Path.Combine(root,"Krock.mp3"));db.Rename(renamed,"Krock.mp3",false);throw new Exception("Kollision accepterades");}catch(System.ComponentModel.Win32Exception){}
                Check(File.Exists(renamed) && db.Query(root,false,[]).Rows.Count==1,"Namnkrock bevarar fil och index");
                File.Delete(Path.Combine(root,"Krock.mp3"));
                Directory.Delete(child, true); scanner.Run(root, default); Check(!db.Paths("folders").Contains(child) && db.Query(root, true, []).Rows.Count == 1, "Borttagen undermapp städas");
                CheckUndoKinds(db,temp,renamed);
            }
            if (!Run("duplicates") && !Run("main")) { CheckNoPopups("efter körningen"); return 0; }
            if (!Run("files")) { Directory.Delete(child,true); scanner.Run(root,default); }
            var reopened = new Library(Path.Combine(temp, "test.sqlite")); Check(reopened.Query("", true, []).Rows.Count == 1, "Återöppnat index");
            var inner=Directory.CreateDirectory(Path.Combine(root,"ZipDJ")).FullName;
            if (Run("duplicates")) {
                var rootsDb=new Library(Path.Combine(temp,"roots.sqlite"));
                rootsDb.Init();
                var similar=Directory.CreateDirectory(root+" Extra").FullName;
                var innerFile=Path.Combine(inner,"nested.mp3");
                var siblingFile=Path.Combine(similar,"sibling.mp3");
                File.Copy(renamed,innerFile); File.Copy(renamed,siblingFile);
                using(var c=rootsDb.Open()) foreach(var path in new[]{root,inner,similar})
                    Library.Exec(c,"INSERT INTO roots VALUES($p0)",path);
                new Scanner(rootsDb).Run(root,default);
                File.Copy(renamed,Path.Combine(root,"local-copy.mp3"));
                new Scanner(rootsDb).Run(root,default);
                var allGroups=rootsDb.SaveDuplicates(["Filstorlek"]);
                var rootGroups=rootsDb.SaveDuplicates(["Filstorlek"],root);
                Check(rootsDb.DuplicateGroup(allGroups,1).Count==4 && rootsDb.DuplicateGroup(rootGroups,1).Count==2
                    && rootsDb.DuplicateGroup(rootsDb.SaveDuplicates(["Filstorlek"],inner),1).Count==0,
                    "Biblioteksval före gruppering med överlappande rötter");
                var visibleRoots=rootsDb.Query(Library.BuildQuery("",true,[],hiddenRoots:[root]));
                Check(visibleRoots.Rows.Count==2 && rootsDb.Query(Library.BuildQuery("",true,[],viewId:allGroups,hiddenRoots:[root])).Rows.Count==4,
                    "Dold rot lämnar överlappande bibliotek och virtuella resultat orörda");
                var extra=new[]{"one.mp3","two.mp3"}.Select(n=>Path.Combine(similar,n)).ToArray();
                foreach(string file in extra){File.Copy(renamed,file);using var stream=new FileStream(file,FileMode.Append);stream.WriteByte(0);}
                new Scanner(rootsDb).Run(similar,default);
                CheckReview(rootsDb,rootsDb.SaveDuplicates(["Filstorlek"]),Path.Combine(temp,"review.json"));
                foreach(string file in extra)File.Delete(file);
                new Scanner(rootsDb).Run(similar,default);
                var candidate=rootsDb.DuplicateGroup(rootGroups,1).Single(f=>f.Path==Path.Combine(root,"local-copy.mp3"));
                try{rootsDb.RecycleDuplicate(rootGroups,1,candidate,_=>throw new OperationCanceledException());}catch(OperationCanceledException){}
                Check(rootsDb.DuplicateGroup(rootGroups,1).Count==2 && File.Exists(innerFile),"Avbruten städning återställer indexet");
                var recycleMethod=typeof(LibraryWorkspace).Assembly.GetType("MyLibrary.App.RecycleBin")!.GetMethod("Send",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
                rootsDb.SaveReviewMarks(rootGroups,[candidate.Path]);
                var memberships=rootsDb.RecycleDuplicate(rootGroups,1,candidate,p=>recycleMethod.Invoke(null,[p,(nint)0]));
                Check(!File.Exists(candidate.Path) && File.Exists(innerFile) && File.Exists(renamed) && rootsDb.DuplicateGroup(rootGroups,1).Count==0
                    && rootsDb.DuplicateGroup(allGroups,1).Count==3,"Windows tar emot testkopian och bara den färdigstädade gruppen försvinner");
                var deleted=MyLibrary.Undo.UndoItem.Recycled(candidate.Path,candidate.Size,memberships);
                var undoPath=Path.Combine(temp,"duplicate-undo.sqlite");
                new UndoHistory(undoPath).Record(UndoItem.RecycleKind,"Radera",[deleted]);
                void RevertDeletion(bool redo){
                    var log=new UndoHistory(undoPath);
                    Check(log.Run(rootsDb,log.Next(redo)!.Id,null,redo,p=>recycleMethod.Invoke(null,[p,(nint)0])).Done==1,
                        redo?"Gör om radering av dublett":"Ångra radering från sparad historik");
                }
                RevertDeletion(false);
                Check(rootsDb.ReviewMarks(rootGroups).Contains(candidate.Path) && rootsDb.DuplicateGroup(rootGroups,1).Count==2 && rootsDb.DuplicateGroup(allGroups,1).Count==4,
                    "Ångra återställer länkar i båda dublettresultaten");
                var newer=rootsDb.SaveDuplicates(["Filstorlek"]);
                RevertDeletion(true);
                RevertDeletion(false);
                Check(rootsDb.DuplicateGroup(newer,1).Count==4,"Upprepad ångring återställer även nya dublettresultat");
                rootsDb.RemoveView(rootGroups);
                Check(rootsDb.Views().All(v=>v.Id!=rootGroups) && File.Exists(renamed),"Ta bort en virtuell mapp");
                new Scanner(rootsDb).Run(root,default);
                Check(rootsDb.RemoveRoot(inner) && rootsDb.Query(inner,false,[]).Rows.Count==1,"Borttagen underrot täcks fortsatt av föräldern");
                using(var c=rootsDb.Open()) Library.Exec(c,"INSERT INTO roots VALUES($p0)",inner);
                Check(rootsDb.RemoveRoot(root) && !rootsDb.RemoveRoot(root),"Rot tas bort en gång");
                Check(!rootsDb.Paths("folders").Contains(root) && rootsDb.Paths("folders").Contains(inner)
                    && rootsDb.Query(root,false,[]).Rows.Count==0 && rootsDb.Query(inner,false,[]).Rows.Count==1
                    && rootsDb.Query(similar,false,[]).Rows.Count==1,"Överlappande rot och snarlik grannmapp bevaras");
                Check(File.Exists(renamed) && File.Exists(innerFile) && File.Exists(siblingFile),"Alla originalfiler ligger kvar");
                // Keep the existing UI fixture's folder scope independent of the overlap and undo checks.
                File.Delete(candidate.Path);
                File.Delete(innerFile);
            }
            if (!Run("main")) { CheckNoPopups("efter körningen"); return 0; }
            // The tree checks need a saved duplicate search even when only the main group runs.
            if(!reopened.Views().Any(view=>view.Duplicates))reopened.SaveDuplicates(["Artist","Titel"]);
            string config = Path.Combine(temp, "settings.json"); new Settings { Dark = true, Folder = root, Text = "Alice", Tab = 1, Columns=[new ColumnState("Album",140,3,true)] }.Save(config);
            using (var host = new WorkspaceHost(reopened, config))
            {
                var ws=host.Workspace;
                var list=ws.List; var grid=list.List;
                void PumpUntil(Func<bool> ready) {
                    var deadline=Environment.TickCount64+4500;
                    while(!ready() && Environment.TickCount64<deadline){PumpDispatcher();Thread.Sleep(12);}
                    Check(ready(),"UI-händelse slutförd");
                }
                PumpUntil(()=>grid.Items.Count==1);
                Check(grid.Items.Count == 1, "Start med sparad sökning i WPF-listan");
                bool Shown(string name)=>list.Column(name) is {Visibility:SW.Visibility.Visible};
                Check(Shown("Key") && Shown("Energi"),"DJ-kolumner visas i befintlig layout");
                Check(!Shown("Album") && Shown("Sökväg"),"Kolumnval återställs i listan");
                Check(Math.Abs(list.Column("Album")!.Width.Value-140*96.0/SW.Media.VisualTreeHelper.GetDpi(list).PixelsPerInchX)<1,"Äldre kolumnbredd i pixlar läses om till DIP");
                var gridTable=list.Table!;
                var originalRow=gridTable.Rows[0];
                int mutations=0;
                gridTable.DefaultView.ListChanged+=(_,_)=>mutations++;
                // The timer stops before LoadRows awaits SQLite. Wait for the new table before holding a cell.
                void Settle()=>PumpUntil(()=>!Field<SW.Threading.DispatcherTimer>(ws,"refresh").IsEnabled &&
                    !Field<bool>(ws,"fullReloadPending") && Field<HashSet<string>>(ws,"pendingPaths").Count==0);
                void RunPass(bool manual){
                    ws.Scan.Start(false,manual);
                    PumpUntil(()=>!ws.Scan.Running);
                    Settle();
                }
                RunPass(false);
                Check(ReferenceEquals(gridTable,list.Table) && mutations==0,"Oförändrad bakgrundsskanning lämnar listan orörd");
                ws.SetBackgroundScan(false);
                Check(!Field<Settings>(ws,"state").BackgroundScan,"Avstängd bakgrundsskanning");
                string added=Path.Combine(root,"En annan.mp3"); File.Copy(renamed,added);
                RunPass(false);
                Check(grid.Items.Count==1,"Automatisk skanning avstängd");
                list.SetCurrent(list.Rows.First(),"Titel",true);
                RunPass(true);
                Check(grid.Items.Count==2 && ReferenceEquals(gridTable,list.Table) && Equals(list.CurrentRow?["Sökväg"],renamed) &&
                    Equals(list.SelectedRows.Single()["Sökväg"],renamed),"Manuell skanning lägger till en rad och bevarar vald fil");
                using(var edit=TagLib.File.Create(added)){edit.GetTag(TagLib.TagTypes.Id3v2,true).Title="Ändrad titel";edit.Save();}
                RunPass(true);
                Check(gridTable.Rows.Find(added)!["Titel"].Equals("Ändrad titel") && ReferenceEquals(gridTable.Rows.Find(renamed),originalRow),"Ändrad fil uppdateras på plats");
                File.Delete(added); RunPass(true);
                Check(grid.Items.Count==1 && ReferenceEquals(gridTable.Rows[0],originalRow),"Borttagen fil tar bara bort sin rad");
                SW.Controls.TextBox Hold(string column) {
                    var row=list.Rows.First();
                    list.SetCurrent(row,column,true);
                    // Finish the horizontal ScrollIntoView before pressing. Scrolling cancels a real hold.
                    grid.UpdateLayout();
                    PumpDispatcher();
                    ListMouse(list,row,column,true);
                    PumpUntil(()=>list.Editor!=null);
                    ListMouse(list,row,column,false);
                    return list.Editor!;
                }
                var editor=Hold("Titel"); editor.Text="Avbryt mig";
                WpfKey(editor,SW.Input.Key.Escape);
                PumpUntil(()=>list.Editor==null);
                Check((string)reopened.Query(root,true,[]).Rows[0]["Titel"]=="Sommarnatt","Escape avbryter cellen");
                editor=Hold("Titel"); editor.Text="UI-prov";
                WpfKey(editor,SW.Input.Key.Enter);
                PumpUntil(()=>grid.Items.Count==1 && Equals(list.Rows.First()["Titel"],"UI-prov"));
                using(var f=TagLib.File.Create(renamed)) Check(f.Tag.Title=="UI-prov","Långklick och Enter sparar från listan");
                ws.Undo();
                PumpUntil(()=>grid.Items.Count==1 && Equals(list.Rows.First()["Titel"],"Sommarnatt"));
                Console.WriteLine("Ångra återställer senaste celländringen");
                list.SetCurrent(list.Rows.First(),"Titel",true);
                WpfKey(grid,SW.Input.Key.F2);
                PumpUntil(()=>list.Editor!=null);
                editor=list.Editor!;
                editor.Text="Tabprov";
                var editable=list.VisibleColumns.Where(c=>Library.Editable(MyLibrary.Shell.Tracks.LibraryList.Name(c))).OrderBy(c=>c.DisplayIndex).ToList();
                var nextColumn=MyLibrary.Shell.Tracks.LibraryList.Name(editable[editable.IndexOf(list.Column("Titel")!)+1]);
                WpfKey(editor,SW.Input.Key.Tab);
                PumpUntil(()=>list.CurrentField==nextColumn && list.Editor!=null && list.Editor!=editor);
                using(var f=TagLib.File.Create(renamed)) Check(f.Tag.Title=="Tabprov","F2 öppnar cellen och Tab sparar före redigering av nästa synliga kolumn");
                WpfKey(list.Editor!,SW.Input.Key.Escape);
                PumpUntil(()=>list.Editor==null);
                Settle();
                editor=Hold("Sökväg");Check(list.CurrentField=="Sökväg","Rätt cell för flytt");
                editor.Text=new string('x',160);
                editor.CaretIndex=editor.Text.Length;
                editor.ScrollToEnd();
                PumpDispatcher();
                Check(editor.HorizontalOffset>0 && list.Editor==editor,"Horisontell rullning i sökvägsrutan behåller redigeringen");
                editor.Text=outside;
                WpfKey(editor,SW.Input.Key.Enter);
                var moved=Path.Combine(outside,Path.GetFileName(renamed));
                PumpUntil(()=>grid.Items.Count==1 && Equals(list.Rows.First()["Sökväg"],moved));
                Check(File.Exists(moved) && reopened.Query(root,true,[]).Rows.Count==0,"Flyttad fil visas kvar i den öppna mappen");
                ws.Undo();
                PumpUntil(()=>File.Exists(renamed) && grid.Items.Count==1 && Equals(list.Rows.First()["Sökväg"],renamed));
                Settle();
                Check(grid.Items.Count==1 && !File.Exists(moved),"Ctrl+Z efter flytt via Sökväg ger exakt en rad med den gamla sökvägen");
                ws.Redo();
                PumpUntil(()=>File.Exists(moved) && grid.Items.Count==1 && Equals(list.Rows.First()["Sökväg"],moved));
                Settle();
                Check(grid.Items.Count==1 && !File.Exists(renamed),"Ctrl+Y efter ångrad flytt ger exakt en rad med den nya sökvägen");
                list.SetCurrent(list.Rows.First(),"Titel",true);
                WpfKey(grid,SW.Input.Key.F2);
                PumpUntil(()=>list.Editor!=null);
                list.Editor!.Text="Efterflytt";
                WpfKey(list.Editor!,SW.Input.Key.Enter);
                PumpUntil(()=>list.Editor==null && Equals(list.Rows.First()["Titel"],"Efterflytt"));
                Settle();
                string MovedTitle(){using var f=TagLib.File.Create(moved);return f.Tag.Title;}
                ws.Undo();
                PumpUntil(()=>MovedTitle()=="Tabprov" && Equals(list.Rows.First()["Titel"],"Tabprov"));
                Settle();
                Check(grid.Items.Count==1 && Equals(list.Rows.First()["Titel"],"Tabprov"),"Ctrl+Z av taggändring på utflyttad fil visar det återställda värdet i den kvarvarande raden");
                ws.Redo();
                PumpUntil(()=>MovedTitle()=="Efterflytt" && Equals(list.Rows.First()["Titel"],"Efterflytt"));
                Settle();
                Check(grid.Items.Count==1 && Equals(list.Rows.First()["Titel"],"Efterflytt"),"Ctrl+Y av taggändring på utflyttad fil visar det nya värdet i den kvarvarande raden");
                ws.SelectFolder("");
                PumpUntil(()=>grid.Items.Count==0);
                IReadOnlyList<MenuEntry> Menu(string key)=>ws.FolderMenu(key);
                bool IsSeparator(MenuEntry entry)=>entry.Run==null && entry.Children==null;
                string? SavedKey()=>AllFolders(ws.Folders).Select(node=>node.Key)
                    .FirstOrDefault(key=>Menu(key).FirstOrDefault()?.Title=="Öppna dubletter…");
                PumpUntil(()=>SavedKey()!=null);
                var savedKey=SavedKey()!;
                Check(MenuItem(Menu(savedKey),"Exportera") is {Run:null,Children:{} formats} &&
                    formats.Select(entry=>entry.Title).SequenceEqual(["M3U-spellista…","CSV med taggar…","Kopiera till mapp…"]),
                    "Sparad dublettsökning visar Öppna dubletter först och en exportmeny med alla format");
                Check(!ws.Folders[0].Children.Any(n=>n.Key==root),"Tom fysisk rot döljs efter omläsning");
                File.Copy(moved,renamed);
                RunPass(true);
                FolderEntry RootNode()=>ws.Folders[0].Children.Single(n=>n.Key==root);
                Check(Menu(root).Concat(Menu(savedKey)).Where(entry=>!IsSeparator(entry)).All(entry=>entry.Icon!=default),
                    "Ikoner på alla mappkommandon");
                var renameLabel=OnWpfDialog("Döp om biblioteksmapp",dialog=>{
                    WpfControl<SW.Controls.TextBox>(dialog).Text="DJ-musik";WpfClick(dialog,"Spara");});
                MenuItem(Menu(root),"Döp om biblioteksmapp…").Run!();
                renameLabel();
                Check(RootNode().Name=="DJ-musik" && Settings.Load(config).RootNames[root]=="DJ-musik" && Directory.Exists(root),"Biblioteksnamnet sparas med ursprunglig sökväg");
                // A plain subfolder below the library root, added to the navigation tree like the scanner's folders.
                var rootNav=Invoke(ws,"Node",root)!;
                rootNav.GetType().GetMethod("Add")!.Invoke(rootNav,[inner,"Test",inner]);
                Check(Menu(inner)[^1].Title=="Döp om mapp…" && !Menu(inner).Any(entry=>entry.Title=="Ta bort bibliotek…"),"Vanlig undermapp saknar borttagning");
                foreach(bool yes in new[]{false,true}){
                    var entries=Menu(root);
                    Check(entries[^1].Title=="Ta bort bibliotek…" && entries[^1].Enabled && IsSeparator(entries[^2]) && entries[^3].Title=="Döp om mapp på disken…",
                        "Ta bort mapp ligger under namnbyte och avskiljare");
                    var answer=Answer("Ta bort mapp",yes?6:7);
                    entries[^1].Run!();
                    answer.GetAwaiter().GetResult();
                    PumpUntil(()=>!Field<bool>(ws,"writing"));
                    Check(reopened.Paths("roots").Contains(root)!=yes,yes?"Ja avregistrerar biblioteksroten":"Nej behåller biblioteksroten");
                }
                using(var c=reopened.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",root);
                RunPass(true);
                {
                    bool guided=false;
                    var wizard=OnWpfDialog("Sök dubletter",dialog=>{
                        Check(WpfControl<SW.Controls.ComboBox>(dialog,"Sök i bibliotek").SelectedItem?.ToString()==RootNode().Name,"Guiden erbjuder fysiska bibliotek");
                        var next=WpfControl<SW.Controls.Primitives.ButtonBase>(dialog,"Nästa");
                        WpfCheck(dialog,"Artist",true);
                        Check(!next.IsEnabled,"Guiden kräver ett andra ID3-fält");
                        WpfCheck(dialog,"Titel",true);
                        WpfClick(dialog,"Nästa");guided=SW.Automation.AutomationProperties.GetName(next)=="Sök";WpfClick(dialog,"Sök");
                    });
                    MenuItem(Menu(root),"Sök dubletter…").Run!();
                    wizard();
                    PumpUntil(()=>list.Column("Dublettgrupp")!=null);
                    Check(guided && SelectedEntry(ws).Name.StartsWith("Dublett sök"),"Guiden öppnar sin sparade virtuella mapp");
                }
                using(var gate=new ManualResetEventSlim()){
                    var resultId=reopened.Views().Max(v=>v.Id);
                    try {
                        Invoke(ws,"SaveResult",new Func<long>(()=>{gate.Wait();return resultId;}));
                        Check(ws.Saving && grid.Cursor!=SW.Input.Cursors.Wait,"Bakgrundssökningen visar status med vanlig pekare");
                    } finally {gate.Set();}
                    PumpUntil(()=>!ws.Saving);
                }
                ws.Scan.Start(false,true);
                Invoke(ws,"HandleScanCommand");
                PumpUntil(()=>!ws.Scan.Running);
                Check(Settings.Load(config).ScanPaused,"Paus sparas före stängning");
                host.Close();
            }
            using(var restored=new WorkspaceHost(reopened,config)){
                var ws=restored.Workspace;
                Check(ws.ScanLabel=="Återuppta skanning","Pausat läge återställt i nytt huvudfönster");
                Invoke(ws,"HandleScanCommand");
                var deadline=Environment.TickCount64+5000;
                while(ws.ScanLabel!="Skanna nu" && Environment.TickCount64<deadline){PumpDispatcher();Thread.Sleep(12);}
                restored.Close();
                Check(!Settings.Load(config).ScanPaused && ws.ScanLabel=="Skanna nu","Återupptagen skanning blir färdig");
            }
            Check(!Settings.Load(config).BackgroundScan && Settings.Load(config).Dark && Settings.Load(config).Tab == 1 && Settings.Load(config).Columns.Any(c=>c.Name=="Album" && c.Hidden) && Settings.Load(config).ColumnsInDip, "Sparade inställningar");
            CheckNoPopups("efter körningen");
        }
        finally { ClosePopups(); Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(temp, true); }
        return 0;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetKeyboardState([System.Runtime.InteropServices.Out] byte[] keys);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetKeyboardState(byte[] keys);

    // Answers the next themed message dialog with this caption through MessageDialog.Present. The result is the expected
    // text when the message matches it (and, with requireDefaultOk, OK is the default button), otherwise the caption.
    static Task<string> Answer(string title,int button,string? expectedText=null,bool requireDefaultOk=false)
    {
        var tcs=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock(answers)answers.Add((title,button,expectedText,requireDefaultOk,tcs));
        if(!answering){
            answering=true;
            var shown=MyLibrary.Shell.Dialogs.MessageDialog.Present;
            MyLibrary.Shell.Dialogs.MessageDialog.Present=request=>{
                (string Title,int Button,string? Text,bool DefaultOk,TaskCompletionSource<string> Done) next;
                lock(answers){
                    int index=answers.FindIndex(a=>a.Title==request.Caption && !a.Done.Task.IsCompleted);
                    if(index<0)return shown(request);
                    next=answers[index];answers.RemoveAt(index);
                }
                Console.WriteLine("Testdialog: "+request.Caption);
                bool exact=next.Text!=null && request.Text==next.Text;
                if(next.DefaultOk)exact&=request.Buttons is SW.MessageBoxButton.OK or SW.MessageBoxButton.OKCancel &&
                    request.Default is SW.MessageBoxResult.None or SW.MessageBoxResult.OK;
                next.Done.TrySetResult(exact?next.Text!:request.Caption);
                return next.Button switch {6=>SW.MessageBoxResult.Yes,7=>SW.MessageBoxResult.No,2=>SW.MessageBoxResult.Cancel,_=>SW.MessageBoxResult.OK};
            };
        }
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
    static readonly List<(string Title,int Button,string? Text,bool DefaultOk,TaskCompletionSource<string> Done)> answers=[];
    static bool answering;

    static void CheckGenres(string temp,string mp3,string aif)
    {
        var funky=Enumerable.Range(0,79).Select(i=>new Library.GenreTrack(i.ToString(),"","",i==0?"Funky":"Funky ")).ToList();
        var funkyTargets=Library.GenreSuggestions(Library.GenreCounts(funky));
        Check(!funkyTargets.ContainsKey("Funky") && funkyTargets["Funky "].Name=="Funky" &&
            Library.PreviewGenres(funky,["Funky "],funkyTargets["Funky "].Name).Count==78,
            "Funky (1) och Funky med slutblanksteg (78) ger ett verkställbart förslag för de 78 låtarna");
        var dir=Directory.CreateDirectory(Path.Combine(temp,"genreprov")).FullName;
        var db=new Library(Path.Combine(temp,"genres.sqlite"));db.Init();
        using(var c=db.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",dir);
        string rare=Path.Combine(dir,"Test.aif");
        File.Copy(mp3,Path.Combine(dir,"A.mp3"));File.Copy(mp3,Path.Combine(dir,"B.mp3"));File.Copy(aif,rare);
        new Scanner(db).Run(dir,default);
        foreach(string path in Directory.GetFiles(dir))db.SetIndexedTag(path,"Genre",path==rare?"Hosue / Disco":"House");
        db.SetIndexedTag(rare,"Kommentar","Ny kommentar");
        string historyFile=Path.Combine(temp,"genres-undo.sqlite");
        var history=new UndoHistory(historyFile);
        void Write(Library.GenreChange change){
            var edit=db.WriteGenreChange(change);
            history.Record("genre","Genre",[UndoItem.Tag(edit.Path,"Genre",edit.Before,edit.After,edit.Version)]);
        }
        UndoResult Step(UndoHistory steps,bool redo)=>steps.Run(db,steps.Next(redo)!.Id,null,redo,_=>{});
        var tracks=db.GenreTracks();var counts=Library.GenreCounts(tracks);
        Check(Library.SuggestGenre(counts.Single(g=>g.Name=="Hosue"),counts) is {Name:"House",Count:2},"Bokstavsbyte föreslår den större genren");
        var first=Library.PreviewGenres(tracks,["Hosue"],"House").Single();
        Check(first.Path==rare && first.After=="House / Disco" && history.Steps().Count==0,"Förhandsvisning bevarar övriga genrer");
        Write(first);
        var next=Library.PreviewGenres(db.GenreTracks(),["Disco"],"House").Single();
        Check(next.After=="House","Målgenren förekommer en gång efter sammanslagning");
        Write(next);
        var reopened=new UndoHistory(historyFile);
        Check(Step(reopened,false).Done==1 && Step(reopened,false).Done==1 && reopened.Next(false)==null,"Två ångringar efter omstart");
        using(var audio=TagLib.File.Create(rare))
            Check(audio.Tag.Genres.SequenceEqual(["Hosue","Disco"]) && audio.Tag.Comment=="Ny kommentar" &&
                db.GenreTracks().Single(t=>t.Path==rare).Genre=="Hosue / Disco","Ångring återställer genre utan att skriva över andra taggar");
        Check(Step(reopened,true).Done==1 && db.GenreTracks().Single(t=>t.Path==rare).Genre=="House / Disco","Gör om skriver ändringen igen");
        var redone=reopened.Next(false)!;
        db.SetIndexedTag(rare,"Genre","Garage");
        var conflict=Step(reopened,false);
        Check(conflict.Done==0 && conflict.Issues.Single().Reason.Contains("ändrats") && reopened.Next(false)?.Id==redone.Id &&
            db.GenreTracks().Single(t=>t.Path==rare).Genre=="Garage","Konflikt lämnar en senare ändrad fil och steget orörda");

        db.SetIndexedTag(rare,"Genre"," Hosue  / Disco");
        string config=Path.Combine(temp,"genre-settings.json");new Settings{BackgroundScan=false,Dark=true}.Save(config);
        CheckGenreWindow(db,config,rare);
        var remaining=db.GenreTracks();
        var changed=remaining[0];var unrelated=remaining[1];
        using(var audio=TagLib.File.Create(changed.Path)){audio.Tag.Genres=["Ny genre"];audio.Save();}
        File.Delete(unrelated.Path);
        var notices=db.CheckGenreFiles([changed],force:true);
        var refreshed=db.GenreTracks();
        Check(notices.Single().Contains(changed.Path) && refreshed.Single(t=>t.Path==changed.Path).Genre=="Ny genre" &&
            refreshed.Contains(unrelated),"Omläsning hämtar ändrad ID3-genre och lämnar orelaterade sökvägar orörda");

        string multi=Path.Combine(dir,"ID3v23.mp3");
        File.Copy(mp3,multi);
        using(var audio=TagLib.File.Create(multi)){
            var tag=(TagLib.Id3v2.Tag)audio.GetTag(TagLib.TagTypes.Id3v2,true);
            tag.Version=3;
            TagLib.Id3v2.TextInformationFrame.Get(tag,"TCON",true).Text=["Soul ","5"," Disco"];
            audio.Save();
        }
        new Scanner(db).Run(dir,default);
        var cleanSoul=Library.PreviewGenres(db.GenreTracks(),["Soul "],"Soul").Single();
        Check(cleanSoul.Before=="Soul  / Funk /  Disco" && cleanSoul.After=="Soul / Funk /  Disco",
            "ID3v2.3 med numerisk Funk och inledande blanksteg i Disco återger det rapporterade fallet");
        string sub=Directory.CreateDirectory(Path.Combine(dir,"undermapp")).FullName;
        string copy1=Path.Combine(sub,"kopia.mp3"),copy2=Path.Combine(sub,"andra.mp3");
        File.Copy(multi,copy1);File.Copy(multi,copy2);new Scanner(db).Run(sub,default);
        long parent=db.NewCollection("Virtuellt",null),child=db.NewCollection("Urval",parent);
        db.CollectionFiles(child,[copy1,copy2],true);
        foreach(var scoped in new[]{Library.BuildQuery(sub,true,[]),Library.BuildQuery("",true,[],collection:parent)}){
            var paths=new[]{copy1,copy2}.ToHashSet(StringComparer.OrdinalIgnoreCase);
            Check(paths.SetEquals(db.GenreTracks(scoped).Select(t=>t.Path)),"Genre Cleanup begränsas till mappens låtar");
            long result=db.SaveDuplicates(["Filstorlek"],source:scoped);
            Check(paths.SetEquals(db.DuplicateGroup(result,1).Select(t=>t.Path)),"Dubletter grupperas först efter mappurvalet");
        }
        Write(cleanSoul);
        void CheckSavedGenres(string soul){
            using var audio=TagLib.File.Create(multi);
            var tag=(TagLib.Id3v2.Tag)audio.GetTag(TagLib.TagTypes.Id3v2,false);
            Check(tag.Version==3 && tag.Genres.SequenceEqual([soul,"Funk"," Disco"]) &&
                db.GenreTracks().Single(t=>t.Path==multi).Genre==string.Join(" / ",tag.Genres),
                "Verkställ och ångring bevarar övriga genrer exakt i MP3 och SQLite: ["+soul+"]");
        }
        CheckSavedGenres("Soul");
        Step(history,false);
        CheckSavedGenres("Soul ");
    }

    static void CheckExport(string temp,string sample)
    {
        string root=Directory.CreateDirectory(Path.Combine(temp,"export-source")).FullName;
        string secondDir=Directory.CreateDirectory(Path.Combine(root,"andra")).FullName;
        string first=Path.Combine(root,"Låt.mp3"),second=Path.Combine(secondDir,"Låt.mp3");
        File.Copy(sample,first);File.Copy(sample,second);
        using(var audio=TagLib.File.Create(second)){audio.Tag.Comment="Text med \"citat\", och radbrytning\nrad två";audio.Save();}
        var db=new Library(Path.Combine(temp,"export.sqlite"));db.Init();
        db.AddRoot(root);
        ILibraryExport exporter=new LibraryExport(db);
        new Scanner(db).Run(root,default);
        long parent=db.NewCollection("Export"),child=db.NewCollection("Del",parent);
        db.CollectionFiles(parent,[first],true);db.CollectionFiles(child,[first,second],true);
        long search=db.SaveSearch(Library.BuildQuery(secondDir,false,[]));
        string playlist=Path.Combine(temp,"set.m3u"),csv=Path.Combine(temp,"taggar.csv");
        exporter.Run(search,true,ExportFormat.M3u,playlist);
        Check(File.ReadAllLines(playlist).SequenceEqual(["#EXTM3U",second]),"Sparad sökning exporterar enbart sina träffar");
        exporter.Run(parent,false,ExportFormat.Csv,csv);
        Check(File.ReadAllText(csv).Contains("Text med \"\"citat\"\", och radbrytning\nrad två") && File.ReadAllText(csv).Contains("\"Energi\""),"CSV bevarar taggar, citattecken och radbrytningar");
        var target=Directory.CreateDirectory(Path.Combine(temp,"platt")).FullName;
        var result=exporter.Run(parent,false,ExportFormat.Copy,target);
        var files=Directory.GetFiles(target);
        Check(result.Exported==2 && files.Length==2 && File.Exists(Path.Combine(target,"Låt (2).mp3"))
            && files.Select(f=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).ToHashSet()
                .SetEquals(new[]{first,second}.Select(f=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))))),"Platt kopiering bevarar båda filernas innehåll vid namnkrock");
        File.Delete(second);new Scanner(db).Run(root,default);
        result=exporter.Run(parent,false,ExportFormat.M3u,playlist);
        Check(result.Skipped==1 && File.ReadAllLines(playlist).SequenceEqual(["#EXTM3U",first]),"M3U hoppar över död länk och tar med varje sökväg en gång");
        using var host=new WorkspaceHost(db,Path.Combine(temp,"export-settings.json"));
        var opened=new List<string>();
        host.Workspace.GetType().GetProperty("OpenLog",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(host.Workspace,(Action<string>)opened.Add);
        string logs=Path.Combine(temp,IssueLog.FolderName);
        foreach(var (button,label) in new[]{(6,"Yes"),(7,"No")}){
            var log=Answer("Export",button);
            var answer=Answer("M3U-export klar",button);
            bool open=(bool)Invoke(host.Workspace,"ShowExportResult",result,ExportFormat.M3u,playlist)!;
            log.GetAwaiter().GetResult();answer.GetAwaiter().GetResult();
            Check(open==(button==6) && opened.Count==1,"M3U-export med överhoppad fil respekterar "+label+" för loggen och QuickPlay");
        }
        string written=File.ReadAllText(opened[0]);
        Check(Path.GetDirectoryName(opened[0])==logs && Directory.GetFiles(logs).Length==2 && written.Contains("Åtgärd: M3U-export") && written.Contains(second) && written.Contains("Orsak: Död länk"),
            "Loggen hamnar i datamappens Loggar och innehåller den överhoppade filen med orsak");
        var many=new LibraryExport.Result(1,2,[new("a.mp3","Död länk"),new("b.mp3","Åtkomst nekad",Path.Combine(target,"b.mp3"))]);
        var copyLog=Answer("Export",7);
        Invoke(host.Workspace,"ShowExportResult",many,ExportFormat.Copy,target);
        copyLog.GetAwaiter().GetResult();
        string newest=Directory.GetFiles(logs).OrderBy(File.GetCreationTimeUtc).ThenBy(f=>f).Last();
        written=File.ReadAllText(newest);
        Check(opened.Count==1 && written.Contains("Överhoppade eller misslyckade: 2") && written.Contains("a.mp3") && written.Contains("Åtkomst nekad") && written.Contains("Planerat mål: "+Path.Combine(target,"b.mp3")),
            "Loggen listar alla överhoppade filer med planerat mål, och Nej öppnar ingen logg");
        foreach(var format in new[]{ExportFormat.Csv,ExportFormat.Copy})
            Check(!(bool)Invoke(host.Workspace,"ShowExportResult",new LibraryExport.Result(2,0,[]),format,target)!,format+" erbjuder ingen spelarstart");
        Check(Directory.GetFiles(logs).Length==3,"En export utan fel skriver ingen logg");
    }

    static void CheckCollectionDrag(string temp,string sample)
    {
        var db=new Library(Path.Combine(temp,"collections.sqlite"));db.Init();
        string dir=Directory.CreateDirectory(Path.Combine(temp,"collections")).FullName;
        string path=Path.Combine(dir,"set.mp3");File.Copy(sample,path);
        string second=Path.Combine(dir,"two.mp3");File.Copy(sample,second);
        File.Copy(sample,Path.Combine(dir,"unselected.mp3"));
        using(var c=db.Open()) Library.Exec(c,"INSERT INTO roots VALUES($p0)",dir);
        new Scanner(db).Run(dir,default);
        long a=db.NewCollection("A"),b=db.NewCollection("B"),child=db.NewCollection("Child",a);
        long destination=db.NewCollection("Destination");
        long view=db.SaveSearch(Library.BuildQuery(dir,true,[]));
        db.RenameView(view,"Pump up the jam");
        string config=Path.Combine(temp,"collections.json");
        new Settings{BackgroundScan=false,RootNames={[dir]="Single and EP"}}.Save(config);
        var host=new WorkspaceHost(db,config);
        var ws=host.Workspace;
        Check(ws.Folders[0].Name=="Alla Bibliotek","Gemensam rot i biblioteksträdet");
        string KeyOf(string name)=>name=="Alla Bibliotek" ? "" : Folder(ws,name).Key;
        void Drop(string name,bool valid){
            var key=KeyOf(name);
            Check(ws.CanDrop(key)==valid,(valid?"Giltigt":"Ogiltigt")+" släppmål: "+name);
            if(valid)ws.Drop(key);
        }
        var list=ws.List;var grid=list.List;
        long deadline=Environment.TickCount64+5000;
        while(grid.Items.Count<3 && Environment.TickCount64<deadline){PumpDispatcher();Thread.Sleep(10);}
        string firstColumn=MyLibrary.Shell.Tracks.LibraryList.Name(list.VisibleColumns.OrderBy(c=>c.DisplayIndex).First());
        // Virtual keys: Shift 0x10 with left Shift 0xA0, Ctrl 0x11 with left Ctrl 0xA2; WPF reads the left/right keys.
        void ClickRow(System.Data.DataRowView row,int modifier=0){
            byte[] oldKeys=new byte[256];
            if(!GetKeyboardState(oldKeys))throw new Exception("Kunde inte läsa testtrådens tangentstatus");
            var keys=(byte[])oldKeys.Clone();
            if(modifier!=0)keys[modifier]=keys[modifier==0x10?0xA0:0xA2]=0x80;
            if(!SetKeyboardState(keys))throw new Exception("Kunde inte sätta testtrådens tangentstatus");
            try{
                ListMouse(list,row,firstColumn,true);
                ListMouse(list,row,firstColumn,false);
            }finally{SetKeyboardState(oldKeys);}
        }
        var rows=list.Rows.ToArray();
        ClickRow(rows[0]);ClickRow(rows[2],0x10);
        Check(grid.SelectedItems.Count==3,$"Skift+klick markerar ett sammanhängande intervall ({grid.SelectedItems.Count} rader)");
        ClickRow(rows.Single(r=>Equals(r["Filnamn"],"unselected.mp3")),0x11);
        Check(grid.SelectedItems.Count==2,"Ctrl+klick växlar en rad utan att tömma urvalet");
        var pressedRow=list.SelectedRows[0];
        ListMouse(list,pressedRow,firstColumn,true);
        Check(Field<string[]>(ws,"dragTracks").ToHashSet().SetEquals([path,second]),"Tryck på markerad rad behåller båda filerna för länkning");
        Check(!ws.DragIsMove,"Fillänkning är ingen mappflytt");
        Drop("Child",true);
        ListMouse(list,pressedRow,firstColumn,false);
        void DragFolder(string sourceKey,string target,string? invalid=null){
            Check(ws.BeginFolderDrag(sourceKey) && ws.DragIsMove,"Mappen kan dras");
            try{
                if(invalid!=null)Drop(invalid,false);
                Drop(target,true);
            }finally{ws.EndDrag();}
        }
        DragFolder(Folder(ws,"Child").Key,"B","Child");
        Check(db.Query(Library.BuildQuery("",true,[],collection:b)).Rows.Count==2 &&
            db.Query(Library.BuildQuery("",true,[],collection:a)).Rows.Count==0 && File.Exists(path),"Flyttad mapp behåller fillänken och musikfilen");
        DragFolder(Folder(ws,"B").Key,"Destination","Child");
        Check(SelectedParent(ws)?.Name=="Destination" && db.Collections().Single(n=>n.Id==b).ParentId==destination &&
            db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==2,"Eget bibliotek flyttas med undermapp och fillänkar");
        DragFolder(ws.SelectedFolder,"Alla Bibliotek");
        Check(db.Collections().Single(n=>n.Id==b).ParentId==null,"Egen mapp blir eget bibliotek igen");
        DragFolder(Folder(ws,"Pump up the jam").Key,"Destination");
        long pump=db.Collections().Single(n=>n.Name=="Pump up the jam").Id;
        Check(db.Collections().Single(n=>n.Id==pump).ParentId==destination && SelectedParent(ws)!.Name=="Destination" &&
            SelectedEntry(ws).Children.Count==1 && db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==3 &&
            db.Query(Library.BuildQuery("",false,[],collection:destination)).Rows.Count==0,"Sparat resultat och dess ursprungsgren följer med till biblioteket");
        DragFolder(ws.SelectedFolder,"Alla Bibliotek");
        Check(db.Collections().Single(n=>n.Id==pump).ParentId==null && SelectedParent(ws)?.Key=="" &&
            SelectedEntry(ws).Children.Count==1 && db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==0,
            "Pump up the jam återgår till Alla Bibliotek med sitt sparade resultat");
        var pumpNode=SelectedEntry(ws);
        Check(pumpNode.Children[0].Name=="Single and EP","Den ursprungliga biblioteksetiketten bevaras");
        DragFolder(pumpNode.Children[0].Key,"Destination");
        Check(db.Query(Library.BuildQuery("",true,[],collection:pump)).Rows.Count==0 &&
            db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==3,"Single and EP kan flyttas separat med exakt sökträffarna");
        DragFolder(ws.SelectedFolder,"Pump up the jam");
        var named=OnWpfDialog("Ny mapp",dialog=>{WpfControl<SW.Controls.TextBox>(dialog).Text="Favoriter";WpfClick(dialog,"Spara");});
        Invoke(ws,"CreateCollection",pump);
        named();
        Check(SelectedEntry(ws).Name=="Favoriter" && SelectedParent(ws)!.Name=="Pump up the jam",
            "Ny mapp skapas i ett tidigare sparat sökresultat");
        long fresh=db.SaveSearchLibrary(Library.BuildQuery("",true,[],[second]),new Dictionary<string,string>{{dir,"Single and EP"}});
        Check(db.Collections().Single(n=>n.ParentId==fresh).Name=="Single and EP" &&
            db.Query(Library.BuildQuery("",true,[],collection:fresh)).Rows.Count==1 && db.MigrateSearchLibraries(new Dictionary<string,string>()).Count==0,
            "Ny sökning sparas som eget bibliotek med enbart träffarna och upprepad migrering är tom");
        host.Dispose();
        db.CollectionFiles(a,[path],true);
        File.Delete(path);
        var scanner=new Scanner(db);
        scanner.Run(dir,default);
        db=new Library(Path.Combine(temp,"collections.sqlite"));
        db.Init();
        var missing=db.MissingLinks(b).Single();
        var visible=db.Query(Library.BuildQuery("",true,[],collection:b,showMissing:true));
        Check(missing.Node==child && missing.Path==path && visible.Select("Läsfel='Död länk'").Length==1
            && db.Query(dir,true,[]).Rows.Count==2,"Död länk bevaras över omstart medan fysiska indexet städas");
        string[] fields=["Artist","Titel"];
        var choices=db.RepairCandidates(missing,dir,fields);
        Check(choices.Count==2 && db.RepairCandidates(missing,temp,fields).Count==0
            && db.RepairCandidates(missing,dir,["Filnamn"]).Count==0,"Förhandsgranskning matchar valda fält inom registrerad rot");
        try{db.RepairLink(missing,dir,fields,[second,path]);throw new Exception("Ogiltig kandidat accepterades");}catch(IOException){}
        Check(db.MissingLinks(b).Count==1,"Misslyckad reparation lämnar länken kvar");
        using(var repairHost=new WorkspaceHost(db,config)){
            var repair=OnWpfDialog("Reparera döda länkar",dialog=>{
                WpfControl<SW.Controls.ComboBox>(dialog,"Matcha alla valda fält").SelectedItem="Titel + Album";
                Check(WpfControl<SW.Controls.CheckBox>(dialog,"Album").IsChecked==true && WpfControl<SW.Controls.CheckBox>(dialog,"Artist").IsChecked==false,
                    "Standardvalet markerar sina fält");
                WpfClick(dialog,"Förhandsgranska");
                bool Found()=>Logical(dialog).OfType<SW.Controls.CheckBox>().Count(c=>c.Content is string s && s.EndsWith(".mp3",StringComparison.OrdinalIgnoreCase))==2;
                var deadline=Environment.TickCount64+8000;
                while(!Found() && Environment.TickCount64<deadline){PumpDispatcher();Thread.Sleep(10);}
                var hits=Logical(dialog).OfType<SW.Controls.CheckBox>().Where(c=>c.Content is string s && s.EndsWith(".mp3",StringComparison.OrdinalIgnoreCase)).ToArray();
                Check(hits.Length==2 && hits.All(c=>c.IsChecked==false),"Flera reparationsträffar kräver eget val");
                foreach(var hit in hits)hit.IsChecked=true;
                WpfClick(dialog,"Reparera markerade");
                dialog.Close();
            });
            Invoke(repairHost.Workspace,"OpenLinkRepair",b,path);
            repair();
        }
        Check(db.MissingLinks(b).Count==0 && db.Query(Library.BuildQuery("",true,[],collection:b)).Rows.Count==2
            && db.MissingLinks(a).Count==1,"Markerade ersättare slås ihop med befintliga länkar endast i vald mapp");
        File.Copy(sample,path);scanner.Run(dir,default);
        Check(db.MissingLinks(a).Count==0 && db.Query(Library.BuildQuery("",true,[],collection:a)).Rows.Count==1,"Återfunnen sökväg återställer länken automatiskt");
    }

    static void CheckNestedNavigation(string temp,string sample)
    {
        var root=Path.Combine(temp,"Dropbox");
        var nested=Path.Combine(root,"Musik 2026","ZipDJ");
        var sub=Directory.CreateDirectory(Path.Combine(nested,"House")).FullName;
        var path=Path.Combine(sub,"song.mp3");File.Copy(sample,path);
        var db=new Library(Path.Combine(temp,"nested.sqlite"));db.Init();
        using(var c=db.Open()) foreach(var r in new[]{root,nested}) Library.Exec(c,"INSERT INTO roots VALUES($p0)",r);
        new Scanner(db).Run(root,default);
        string config=Path.Combine(temp,"nested.json");
        new Settings{BackgroundScan=false,RootNames={{root,"Dropbox"},{nested,"ZipDJ-bibliotek"}}}.Save(config);
        using(var host=new WorkspaceHost(db,config)){
            var ws=host.Workspace;
            var top=ws.Folders[0].Children.Single(n=>n.Name=="ZipDJ-bibliotek");
            var within=ws.Folders[0].Children.Single(n=>n.Name=="Dropbox").Children[0].Children[0];
            foreach(var node in new[]{top,within}){
                Check(node.Hint==nested && node.Children[0].Name=="House","Samma fysiska underträd i båda biblioteken");
                ws.SelectFolder(node.Key);PumpDispatcher();
                var entries=ws.FolderMenu(node.Key);
                Check((entries[^1].Title=="Ta bort bibliotek…")==(node==top),"Mappmenyn ger rotkommandon bara för biblioteksroten");
                var query=(Library.SearchQuery)Invoke(ws,"CurrentQuery",null,false)!;
                Check(db.Query(query).Rows.Count==1 && query.Parameters["$dir"]==nested,"Båda grenarna söker i ZipDJ");
            }
        }
        using var reopened=new WorkspaceHost(db,config);
        Check(SelectedEntry(reopened.Workspace).Name=="ZipDJ" && SelectedParent(reopened.Workspace)!.Name=="Musik 2026","Vald fysisk gren återställs efter omstart");
    }

    static void CheckNavigation(string temp,string sample)
    {
        var db=new Library(Path.Combine(temp,"navigation.sqlite")); db.Init();
        var root=Directory.CreateDirectory(Path.Combine(temp,"Navigation")).FullName;
        var dirs=Enumerable.Range(0,13).Select(i=>Directory.CreateDirectory(Path.Combine(root,$"Mapp{i:00}")).FullName).ToArray();
        foreach(string dir in dirs) File.Copy(sample,Path.Combine(dir,"index.mp3"));
        using(var c=db.Open()) Library.Exec(c,"INSERT INTO roots VALUES($p0)",root);
        new Scanner(db).Run(root,default);
        foreach(string dir in dirs.Append(root)) File.Copy(sample,Path.Combine(dir,"ny.mp3"));
        var settings=Path.Combine(temp,"navigation.json");
        new Settings{Folder=root,Recursive=false}.Save(settings);
        using var host=new WorkspaceHost(db,settings);
        var ws=host.Workspace;
        void Wait(Func<bool> ready) {
            var end=Environment.TickCount64+10000;
            while(!ready() && Environment.TickCount64<end){ PumpDispatcher(); Thread.Sleep(10); }
            if(!ready())throw new TimeoutException("Mappkö eller databasvy blev inte klar");
        }
        var list=ws.List;var grid=list.List;
        Wait(()=>list.Table!=null);
        Check(db.Query(root,false,[]).Rows.Count==0,"Val av biblioteksrot startar ingen deltaskanning");
        bool sawCache=false;
        ((System.Collections.Specialized.INotifyCollectionChanged)grid.Items).CollectionChanged+=(_,_)=>{
            if(Equals(ws.SelectedFolder,dirs[^1]) && grid.Items.Count==1 &&
                Equals(list.Rows.First()["Filnamn"],"index.mp3"))sawCache=true;
        };
        foreach(string dir in dirs) ws.SelectFolder(dir);
        Wait(()=>db.Query(dirs[2],false,[]).Rows.Count==2 && grid.Items.Count==2);
        Check(sawCache && dirs.Skip(2).All(d=>db.Query(d,false,[]).Rows.Count==2),"Cache före delta och senaste mappen plus tio baksteg");
        Check(dirs.Take(2).All(d=>db.Query(d,false,[]).Rows.Count==1) && db.Query(root,false,[]).Rows.Count==0,"Äldsta mapparna kasseras och syskon skannas inte av misstag");
        using var reading=new ManualResetEventSlim();
        using var release=new ManualResetEventSlim();
        var order=new System.Collections.Concurrent.ConcurrentQueue<string>();
        string first=Path.Combine(dirs[0],"ny.mp3"),second=Path.Combine(dirs[1],"ny.mp3");
        int blockOnce=1;
        TagLib.File.AddFileTypeResolver((source,mime,style)=>{
            if(source.Name==first || source.Name==second)order.Enqueue(source.Name);
            if(source.Name==first && Interlocked.Exchange(ref blockOnce,0)==1) {
                reading.Set();release.Wait(TimeSpan.FromSeconds(15));
            }
            return null;
        });
        void SelectFolder(string path)=>ws.SelectFolder(path);
        try {
            SelectFolder(dirs[0]);Wait(()=>reading.IsSet);
            SelectFolder(dirs[1]);
        } finally { release.Set(); }
        Wait(()=>db.Query(dirs[0],false,[]).Rows.Count==2 && grid.Items.Count==2);
        var reads=order.ToList();
        Check(reads.IndexOf(second)>0 && reads.LastIndexOf(first)>reads.IndexOf(second) &&
            Equals(list.Rows.First()["Sökväg"],Path.Combine(dirs[1],"index.mp3")),
            "Pågående läsning lämnar företräde och återupptas efter den nya mappen");
        SelectFolder(dirs[^1]);Wait(()=>grid.Items.Count>0 && Equals(list.Rows.First()["Sökväg"],Path.Combine(dirs[^1],"index.mp3")));
        ws.SetBackgroundScan(false);
        File.Copy(sample,Path.Combine(dirs[^1],"fem.mp3"));
        WpfKey(grid,SW.Input.Key.F5);
        Wait(()=>grid.Items.Count==3);
        Check(db.Query(dirs[^1],false,[]).Rows.Count==3,"F5 läser om vald mapp med bakgrundsskanning av");
    }

    static void CheckWaveAndCleanup(string temp,string mp3,string aif,byte[] pcm)
    {
        var dir=Directory.CreateDirectory(Path.Combine(temp,"Quality")).FullName;
        string wav=Path.Combine(dir,"Sommarnatt.WAV");
        var wave=new byte[32044];
        Convert.FromHexString("52494646247D000057415645666D74201000000001000100401F0000803E00000200100064617461007D0000").CopyTo(wave,0);
        File.WriteAllBytes(wav,wave);
        string tagged=Path.Combine(dir,"tagged.aif"), untagged=Path.Combine(dir,"plain.aif"), low=Path.Combine(dir,"test.mp3");
        File.Copy(aif,tagged);File.WriteAllBytes(untagged,pcm);File.Copy(mp3,low);
        foreach(var testPath in Directory.GetFiles(dir))File.SetLastWriteTime(testPath,new DateTime(2025,5,4,12,0,0));
        var file=Path.Combine(temp,"quality.sqlite");
        var db=new Library(file);db.Init();
        using(var c=db.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",dir);
        var scan=new Scanner(db).Run(dir,default);
        var track=db.Query(Library.BuildQuery(dir,true,[new("Filnamn","Är exakt","Sommarnatt.WAV","OCH")],media:true)).Rows[0];
        Check(scan.Errors==0 && Equals(track["Titel"],"Sommarnatt") && Equals(track["Längd"],2L) && Equals(track["Artist"],""),"WAV läses med speltid och filnamnstitel");
        Check(!Library.Editable("Titel",wav) && Library.Editable("Filnamn",wav),"WAV skyddas mot taggskrivning");
        wav=db.Rename(wav,"Sommarnatt live.wav",false);
        Check(db.Query(dir,true,[new("Titel","Är exakt","Sommarnatt live","OCH")]).Rows.Count==1,"Namnbyte uppdaterar WAV-titeln");
        var method=typeof(Engine).Assembly.GetType("MyLibrary.Search.DuplicateQuality")!.GetMethod("Find")!;
        List<string> Quality(bool better,params string[] paths){
            var table=new System.Data.DataTable();table.Columns.Add("Sökväg");table.Columns.Add("Dublettgrupp",typeof(long));
            foreach(var path in paths)table.Rows.Add(path,1L);
            return (List<string>)method.Invoke(null,[table,better,CancellationToken.None])!;
        }
        Check(Quality(true,wav,tagged,low).SequenceEqual([tagged]) && Quality(false,wav,low).SequenceEqual([low])
            && Quality(true,wav,untagged).SequenceEqual([wav]) && Quality(false,tagged,untagged).Count==0,"Kvalitetsval med WAV, taggad och otaggad AIF, MP3 och likvärdiga kopior");
        var pn=Path.Combine(temp,"version_PN.AIF");
        File.WriteAllBytes(pn,pcm);
        Check(Quality(true,wav,pn).SequenceEqual([pn]) && Quality(false,wav,pn).SequenceEqual([wav]),"Otaggad okomprimerad _PN.AIF vinner över WAV");
        long view=db.SaveDuplicates(["Ändringsdatum"]);
        var group=db.DuplicateGroup(view,1);
        Check(group.Count==4,"Testgrupp med fyra filer");
        db.SaveReviewMarks(view,[wav,tagged]);
        // Use only private fixtures. Move them to a test directory to exercise the same index transaction.
        var trash=Directory.CreateDirectory(Path.Combine(temp,"quality-trash")).FullName;
        void Recycle(string path)=>File.Move(path,Path.Combine(trash,Path.GetFileName(path)));
        // Hold the scanner inside the audio reader while other connections save and recycle.
        using(var c=db.Open())Library.Exec(c,"UPDATE songs SET duration=NULL WHERE path=$p0",wav);
        using var reading=new ManualResetEventSlim();
        using var resume=new ManualResetEventSlim();
        int armed=1;
        TagLib.File.AddFileTypeResolver((source,mime,style)=>{
            if(source.Name==wav && Interlocked.Exchange(ref armed,0)==1){
                reading.Set();
                resume.Wait(TimeSpan.FromSeconds(25));
            }
            return null;
        });
        var concurrent=Task.Run(()=>new Scanner(db).Run(dir,default));
        try{
            Check(reading.Wait(TimeSpan.FromSeconds(5)),"Skanning väntar på pågående taggläsning");
            new Library(file).SaveReviewMarks(view,[wav,tagged]);
            db.RecycleDuplicate(view,1,group.Single(f=>f.Path==wav),Recycle);
        }finally{resume.Set();concurrent.GetAwaiter().GetResult();}
        Check(db.Query(dir,true,[]).Rows.Count==3,"Samtidig skanning återinför inte den flyttade filen");
        var reopened=new Library(file);
        Check(reopened.ReviewMarks(view).SequenceEqual([tagged]) && reopened.DuplicateGroup(view,1).Count==3,"Påbörjad städning och återstående markering sparas i vyn");
        var owner=new SW.Window{Width=400,Height=300,ShowActivated=false};
        owner.Show();
        nint ownerHandle=new SW.Interop.WindowInteropHelper(owner).Handle;
        void RunProgress(Library.DuplicateFile[] batch,bool fail){
            var paths=batch.Select(f=>f.Path).ToArray();
            Action<int,nint> move=(i,handle)=>{
                Check(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA,"Skalflytt på STA-tråd");
                owner.Dispatcher.Invoke(()=>{
                    var progress=(MyLibrary.Shell.Dialogs.RecycleProgress)SW.Interop.HwndSource.FromHwnd(handle)!.RootVisual;
                    var bar=Logical(progress).OfType<SW.Controls.ProgressBar>().Single();
                    Check(!IsWindowEnabled(ownerHandle) && bar.Value==i && bar.Maximum==paths.Length &&
                        Logical(progress).OfType<SW.Controls.TextBlock>().Any(text=>text.Text==paths[i]),"Modal dialog visar aktuell fil och färdiga flyttar");
                });
                if(fail && i==1)throw new IOException("Testfel");
                reopened.RecycleDuplicate(view,1,batch[i],Recycle);
            };
            var progress=MyLibrary.Shell.Dialogs.RecycleProgress.Run(ownerHandle,false,paths,move);
            Check(progress.Completed==(fail?1:batch.Length) && (fail?progress.Error is IOException:progress.Error==null),
                "Förloppsdialogen stängs med korrekt antal efter flytt eller fel");
        }
        try{
            var remaining=group.Where(f=>f.Path!=wav).ToArray();
            RunProgress(remaining,true);
            RunProgress(remaining.Skip(1).ToArray(),false);
        }finally{owner.Close();}
        Check(reopened.Query(Library.BuildQuery("",true,[],viewId:view,groups:true)).Rows.Count==0 && Directory.GetFiles(trash).Length==4,"Helt markerad grupp kan flyttas och försvinner från den virtuella mappen");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsWindowEnabled(nint window);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent,nint after,string? cls,string? title);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsWindowVisible(nint window);
    [System.Runtime.InteropServices.DllImport("shell32.dll",ExactSpelling=true,PreserveSig=false)]
    static extern void SHGetNameFromIDList(nint pidl,uint format,[System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)]out string name);
    [System.Runtime.InteropServices.DllImport("shell32.dll",ExactSpelling=true)]
    static extern nint ILCombine(nint folder,nint child);
    static void VerifyExplorerNames(string directory,string fileName)
    {
        var shell=typeof(LibraryWorkspace).Assembly.GetType("MyLibrary.App.ShellFile")!;
        var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
        var folder=(nint)shell.GetMethod("ExplorerFolder",flags)!.Invoke(null,[directory])!;
        try{
            SHGetNameFromIDList(folder,0,out var display);
            Check(display==Path.GetFileName(directory),"Utforskaren får mappens fullständiga visningsnamn");
            var child=(nint)shell.GetMethod("ParseChild",flags)!.Invoke(null,[folder,fileName])!;
            try{
                nint full=ILCombine(folder,child);
                try{
                    SHGetNameFromIDList(full,0,out display);
                    Check(display==fileName || display==Path.GetFileNameWithoutExtension(fileName),"Utforskarens markerade fil har sitt långa visningsnamn");
                }finally{System.Runtime.InteropServices.Marshal.FreeCoTaskMem(full);}
            }finally{System.Runtime.InteropServices.Marshal.FreeCoTaskMem(child);}
        }finally{System.Runtime.InteropServices.Marshal.FreeCoTaskMem(folder);}
    }
    delegate bool WindowCallback(nint window,nint data);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool EnumThreadWindows(uint thread,WindowCallback callback,nint data);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint SendMessage(nint window,uint msg,nint wParam,nint lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool PostMessage(nint window,uint msg,nint wParam,nint lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetLastActivePopup(nint window);
}




