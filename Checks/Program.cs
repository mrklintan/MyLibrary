using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.Search;
using MyLibrary.App;
using MyLibrary.UI;

internal class Checks
{
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine(label); }
    [STAThread]
    static int Main(string[] args)
    {
        string[] groups = ["shell", "media", "index", "views", "pause", "tags", "genres", "search", "files", "duplicates", "main", "navigation", "collections", "export"];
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
        ApplicationConfiguration.Initialize();
        var temp = Directory.CreateTempSubdirectory("MyLibrary-check-").FullName;
        try
        {
            if (Run("shell")) {
                var shellPath=typeof(Desk).Assembly.GetType("MyLibrary.App.ShellFile")!.GetMethod("ForOpen",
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
                id3.SetTextFrame("TKEY","08A");
                TagLib.Id3v2.UserTextInformationFrame.Get(id3,"ENERGYLEVEL",true).Text=["6"];
                TagLib.Id3v2.UserTextInformationFrame.Get(id3,"LibraryNote",true).Text=["behåll"];
                f.Save(); }
            if (Run("export")) CheckExport(temp,mp3);
            if (Run("genres")) CheckGenres(temp,mp3,aif);
            if (Run("collections")) CheckCollectionDrag(temp,mp3);
            if (Run("navigation")) { CheckNavigation(temp,mp3); CheckNestedNavigation(temp,mp3); }
            if (Run("media")) CheckWaveAndCleanup(temp,mp3,aif,pcm);
            if (args.All(g=>g is "shell" or "media" or "navigation" or "collections" or "export" or "genres")) return 0;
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
                using(var c=db.Open())Library.Exec(c,"DROP TRIGGER remember_missing_track; ALTER TABLE songs DROP COLUMN musical_key; ALTER TABLE songs DROP COLUMN energy; ALTER TABLE songs DROP COLUMN duration;");
                Check(db.Query(root,true,[]).Rows.Count==2,"Äldre index kan sökas före migrering");
                db.Init();db.Init();
                Check(scanner.Run(root,default).Changed==2 && scanner.Run(root,default).Changed==0,"Befintliga filer indexeras om en gång för DJ-taggar");
                Check(db.Query(root,true,[new("Key","Är exakt","08A","OCH"),new("Energi","Är exakt","6","OCH")]).Rows.Count==2,"Båda filformatens DJ-taggar är sökbara");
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
                foreach(var dateField in new[]{"Skapandedatum","Ändringsdatum"})db.SaveDuplicates([dateField]);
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
                    using var key=db.EditCell(path,"Key","08A","C#");
                    using var energy=db.EditCell(path,"Energi","6","10");
                    using(var f=TagLib.File.Create(path)){
                        var tag=(TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false);
                        var energyFrame=tag.GetFrames<TagLib.Id3v2.UserTextInformationFrame>().Single(x=>x.Description.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase));
                        Check(tag.GetTextAsString("TKEY")=="C#" && energyFrame.Text.Single()=="10" && energyFrame.Description=="ENERGYLEVEL"
                           && tag.Comment=="Kväll" && TagLib.Id3v2.UserTextInformationFrame.Get(tag,"LibraryNote",false).Text.Single()=="behåll","Sparade ID3-ramar och bevarade övriga taggar "+Path.GetExtension(path));
                    }
                    Check(db.Query(root,true,[new("Key","Är exakt","C","OCH")]).Rows.Count==0 && db.Query(root,true,[new("Key","Är exakt","c#","OCH")]).Rows.Count==1,"Exakt tonart skiljer C från C#");
                    db.UndoCell(energy);
                    using var clear=db.EditCell(path,"Energi","6","");
                    using(var f=TagLib.File.Create(path))Check(!((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false)).GetFrames<TagLib.Id3v2.UserTextInformationFrame>().Any(x=>x.Description.Equals("EnergyLevel",StringComparison.OrdinalIgnoreCase)),"Töm energiramen");
                    using var create=db.EditCell(path,"Energi","","7");
                    using(var f=TagLib.File.Create(path))Check(TagLib.Id3v2.UserTextInformationFrame.Get((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2,false),"EnergyLevel",false).Text.Single()=="7","Skapa energiram");
                    using var clearKey=db.EditCell(path,"Key","C#","");
                    db.UndoCell(clearKey);
                    using var resetKey=db.EditCell(path,"Key","C#","08A");
                }
            }
            if (Run("search")) {
                Check(db.Query(root, false, []).Rows.Count == 1 && db.Query(root, true, []).Rows.Count == 2, "Mapp och undermappar");
                foreach (var sep in new[] { "feat", "feat.", "ft", "ft.", "x", "&" }) Check(db.Query(root, true, [new("Alla vanliga", "Innehåller", "Bob " + sep + " Alice", "OCH")]).Rows.Count == 2, "Artistsökning " + sep);
                Check(db.Query(root, true, [new("År", "Är exakt", "2026", "OCH"), new("Kommentar", "Innehåller", "kväll", "OCH")]).Rows.Count == 2, "Avancerad sökning");
            }
            if (Run("tags")) {
                foreach (string path in new[] {mp3,aif})
                {
                    byte[] original=File.ReadAllBytes(path);
                    using var edit=db.EditCell(path,"Titel","Sommarnatt","Dansgolv");
                    using (var file=TagLib.File.Create(path))
                        Check(file.Tag.Title=="Dansgolv" && file.Tag.Album=="Skiva","Tagg sparad i "+Path.GetExtension(path));
                    Check(db.Query(root,true,[new("Alla vanliga","Innehåller","dansgolv","OCH")]).Rows.Count==1,"Sökindex efter cellredigering");
                    db.UndoCell(edit);
                    Check(original.SequenceEqual(File.ReadAllBytes(path)) && db.Query(root,true,[new("Titel","Är exakt","Sommarnatt","OCH")]).Rows.Count==2,"Ångra återställer fil och index");
                }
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
                    using var move=db.EditCell(mp3,"Sökväg",root,dest);
                    Check(File.Exists(move.Path) && !File.Exists(mp3) && db.Query(root,false,[]).Rows.Count==0,"Sökväg flyttar till befintlig mapp");
                    db.UndoCell(move);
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
                using(var edit=db.EditCell(mp3,"Filnamn","Alpha.mp3","Annat namn.mp3")){
                    Check(File.Exists(edit.Path) && !File.Exists(mp3),"Filnamnscell döper om filen");
                    CheckRenamedLinks(edit.Path);
                    db.UndoCell(edit);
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
            }
            if (!Run("duplicates") && !Run("main")) return 0;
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
                var extra=new[]{"one.mp3","two.mp3"}.Select(n=>Path.Combine(similar,n)).ToArray();
                foreach(string file in extra){File.Copy(renamed,file);using var stream=new FileStream(file,FileMode.Append);stream.WriteByte(0);}
                new Scanner(rootsDb).Run(similar,default);
                CheckReview(rootsDb,rootsDb.SaveDuplicates(["Filstorlek"]),Path.Combine(temp,"review.json"));
                foreach(string file in extra)File.Delete(file);
                new Scanner(rootsDb).Run(similar,default);
                var candidate=rootsDb.DuplicateGroup(rootGroups,1).Single(f=>f.Path==Path.Combine(root,"local-copy.mp3"));
                try{rootsDb.RecycleDuplicate(rootGroups,1,candidate,_=>throw new OperationCanceledException());}catch(OperationCanceledException){}
                Check(rootsDb.DuplicateGroup(rootGroups,1).Count==2 && File.Exists(innerFile),"Avbruten städning återställer indexet");
                var recycleMethod=typeof(Desk).Assembly.GetType("MyLibrary.App.RecycleBin")!.GetMethod("Send",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
                rootsDb.RecycleDuplicate(rootGroups,1,candidate,p=>recycleMethod.Invoke(null,[p,(nint)0]));
                Check(!File.Exists(candidate.Path) && File.Exists(innerFile) && File.Exists(renamed) && rootsDb.DuplicateGroup(rootGroups,1).Count==0
                    && rootsDb.DuplicateGroup(allGroups,1).Count==3,"Windows tar emot testkopian och bara den färdigstädade gruppen försvinner");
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
                // Keep the existing UI fixture's folder scope independent of the overlap check.
                File.Delete(innerFile);
            }
            if (!Run("main")) return 0;
            string config = Path.Combine(temp, "settings.json"); new Settings { Dark = true, Floating = true, Folder = root, Text = "Alice", Tab = 1, Columns=[new ColumnState("Album",140,3,true)] }.Save(config);
            using (var form = new Desk(reopened, config))
            {
                Exception? failure=null;
                form.Shown+=(_,_)=>form.BeginInvoke(()=>{ try {
                var until = Environment.TickCount64 + 6000; while (Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(20); if (Find<DataGridView>(form)?.Rows.Count == 1) break; }
                Check(Find<DataGridView>(form)?.Rows.Count == 1 && form.OwnedForms.Length == 1, "Start med sparad sökning och flytande mappanel"); var grid=Find<DataGridView>(form)!;
                Check(grid.Columns["Key"]!.Visible && grid.Columns["Energi"]!.Visible,"DJ-kolumner visas i befintlig layout");
                Check(!grid.Columns["Album"]!.Visible && grid.Columns["Sökväg"]!.Visible,"Kolumnval återställs i listan");
                void PumpUntil(Func<bool> ready) {
                    var deadline=Environment.TickCount64+4500;
                    while(!ready() && Environment.TickCount64<deadline){Application.DoEvents();Thread.Sleep(12);}
                    Check(ready(),"UI-händelse slutförd");
                }
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                T Member<T>(string name)=>(T)typeof(Desk).GetField(name,flags)!.GetValue(form)!;
                var checkbox=FindNamed<CheckBox>(form,"Bakgrundsskanning")!;
                var gridTable=(System.Data.DataTable)grid.DataSource!;
                var originalRow=gridTable.Rows[0];
                int mutations=0;
                gridTable.DefaultView.ListChanged+=(_,_)=>mutations++;
                void RunPass(bool manual){
                    typeof(Desk).GetMethod("StartScan",flags)!.Invoke(form,[false,manual]);
                    PumpUntil(()=>!Member<bool>("scanning"));
                    PumpUntil(()=>!Member<System.Windows.Forms.Timer>("refresh").Enabled && Member<HashSet<string>>("pendingPaths").Count==0);
                }
                RunPass(false);
                Check(ReferenceEquals(gridTable,grid.DataSource) && mutations==0,"Oförändrad bakgrundsskanning lämnar listan orörd");
                checkbox.Checked=false;
                Check(!Member<Settings>("state").BackgroundScan,"Avstängd bakgrundsskanning");
                string added=Path.Combine(root,"En annan.mp3"); File.Copy(renamed,added);
                RunPass(false);
                Check(grid.Rows.Count==1,"Automatisk skanning avstängd");
                grid.CurrentCell=grid.Rows[0].Cells["Titel"];
                RunPass(true);
                Check(grid.Rows.Count==2 && ReferenceEquals(gridTable,grid.DataSource) && Equals(grid.CurrentRow!.Cells["Sökväg"].Value,renamed),"Manuell skanning lägger till en rad och bevarar vald fil");
                using(var edit=TagLib.File.Create(added)){edit.GetTag(TagLib.TagTypes.Id3v2,true).Title="Ändrad titel";edit.Save();}
                RunPass(true);
                Check(gridTable.Rows.Find(added)!["Titel"].Equals("Ändrad titel") && ReferenceEquals(gridTable.Rows.Find(renamed),originalRow),"Ändrad fil uppdateras på plats");
                File.Delete(added); RunPass(true);
                Check(grid.Rows.Count==1 && ReferenceEquals(gridTable.Rows[0],originalRow),"Borttagen fil tar bara bort sin rad");
                var nav=Find<TreeView>(form.OwnedForms[0])!;
                grid.Focus();
                using(var pic=new Bitmap(nav.Width,nav.Height)){
                    nav.DrawToBitmap(pic,new Rectangle(Point.Empty,nav.Size));
                    var rect=nav.SelectedNode!.Bounds;
                    bool marked=false;
                    for(int y=Math.Max(rect.Top,0);y<Math.Min(rect.Bottom,pic.Height);y++)
                        for(int x=Math.Max(rect.Left,0);x<Math.Min(rect.Right,pic.Width);x++)
                            marked|=pic.GetPixel(x,y).ToArgb()==Color.FromArgb(43,89,137).ToArgb();
                    Check(marked,"Mörk vald mapp har blå bakgrund utan trädfokus");
                }
                TextBox Hold(string column) {
                    var cell=grid.Rows[0].Cells[column];grid.CurrentCell=cell;
                    var rect=grid.GetCellDisplayRectangle(cell.ColumnIndex,0,true);
                    var pos=(nint)((rect.Left+5)|((rect.Top+5)<<16));
                    SendMessage(grid.Handle,0x201,1,pos);
                    PumpUntil(()=>grid.Controls.OfType<TextBox>().Any());
                    SendMessage(grid.Handle,0x202,0,pos);
                    return grid.Controls.OfType<TextBox>().Single();
                }
                var editor=Hold("Titel"); editor.Text="Avbryt mig";
                PostMessage(editor.Handle,0x100,(nint)Keys.Escape,0);
                PumpUntil(()=>editor.IsDisposed);
                Check((string)reopened.Query(root,true,[]).Rows[0]["Titel"]=="Sommarnatt","Escape avbryter cellen");
                editor=Hold("Titel"); editor.Text="UI-prov";
                PostMessage(editor.Handle,0x100,(nint)Keys.Enter,0);
                PumpUntil(()=>grid.Rows.Count==1 && Equals(grid.Rows[0].Cells["Titel"].Value,"UI-prov"));
                using(var f=TagLib.File.Create(renamed)) Check(f.Tag.Title=="UI-prov","Långklick och Enter sparar från listan");
                var undoKey=Message.Create(grid.Handle,0x100,(nint)Keys.Z,0);
                var processKey=typeof(Desk).GetMethod("ProcessCmdKey",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                Check((bool)processKey.Invoke(form,[undoKey,Keys.Control|Keys.Z])!,"Ctrl+Z hanteras av listan");
                PumpUntil(()=>grid.Rows.Count==1 && Equals(grid.Rows[0].Cells["Titel"].Value,"Sommarnatt"));
                grid.Focus();
                grid.CurrentCell=grid.Rows[0].Cells["Titel"];
                PostMessage(grid.Handle,0x100,(nint)Keys.F2,0);
                PumpUntil(()=>grid.Controls.OfType<TextBox>().Any());
                editor=grid.Controls.OfType<TextBox>().Single();
                editor.Text="Tabprov";
                var visibleColumns=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible && Library.Editable(c.Name)).OrderBy(c=>c.DisplayIndex).ToList();
                var nextColumn=visibleColumns[visibleColumns.IndexOf(grid.Columns["Titel"]!)+1].Name;
                PostMessage(editor.Handle,0x100,(nint)Keys.Tab,0);
                PumpUntil(()=>grid.CurrentCell?.OwningColumn?.Name==nextColumn && grid.Controls.OfType<TextBox>().Any());
                using(var f=TagLib.File.Create(renamed)) Check(f.Tag.Title=="Tabprov","F2 öppnar cellen och Tab sparar före redigering av nästa synliga kolumn");
                editor=grid.Controls.OfType<TextBox>().Single();
                PostMessage(editor.Handle,0x100,(nint)Keys.Escape,0);
                PumpUntil(()=>editor.IsDisposed);
                editor=Hold("Sökväg");Check(grid.CurrentCell?.OwningColumn?.Name=="Sökväg","Rätt cell för flytt");editor.Text=outside;
                PostMessage(editor.Handle,0x100,(nint)Keys.Enter,0);
                var moved=Path.Combine(outside,Path.GetFileName(renamed));
                PumpUntil(()=>grid.Rows.Count==1 && Equals(grid.Rows[0].Cells["Sökväg"].Value,moved));
                Check(File.Exists(moved) && reopened.Query(root,true,[]).Rows.Count==0,"Flyttad fil visas kvar i den öppna mappen");
                var tree=Find<TreeView>(form.OwnedForms[0])!;
                tree.SelectedNode=tree.Nodes[0];
                PumpUntil(()=>grid.Rows.Count==0);
                if(Environment.GetEnvironmentVariable("MYLIBRARY_CHECK_IMAGE") is {} image){
                    using var bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height);
                    form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.ClientSize));bitmap.Save(image);
                }
                var folderMenu=Member<ContextMenuStrip>("folderMenu");
                var filesMenu=Member<ContextMenuStrip>("fileMenu");
                var savedMenu=Member<ContextMenuStrip>("savedMenu");
                var export=savedMenu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Exportera");
                foreach(bool dark in new[]{false,true}){
                    Member<Settings>("state").Dark=dark;
                    typeof(Desk).GetMethod("Theme",flags)!.Invoke(form,null);
                    savedMenu.Show(form,new Point(10,10));
                    export.ShowDropDown();
                    var sub=export.DropDown;
                    Check(sub.Visible && sub.Renderer==savedMenu.Renderer && sub.ForeColor==savedMenu.ForeColor &&
                        sub.BackColor==savedMenu.BackColor,"Öppen exportmeny följer huvudmenyn i "+(dark?"mörkt":"ljust")+" tema");
                    sub.Items[1].Select();
                    using var pixels=new Bitmap(sub.Width,sub.Height);
                    sub.DrawToBitmap(pixels,sub.ClientRectangle);
                    var normal=sub.Items[0].Bounds;
                    bool readable=false;
                    for(int y=normal.Top+2;y<normal.Bottom-2;y++)
                        for(int x=normal.Left+30;x<normal.Right-8;x++){
                            float brightness=pixels.GetPixel(x,y).GetBrightness();
                            readable|=dark?brightness>0.75f:brightness<0.35f;
                        }
                    var selected=sub.Items[1].Bounds;
                    Check(readable && pixels.GetPixel(selected.Right-8,selected.Top+selected.Height/2).ToArgb()==grid.DefaultCellStyle.SelectionBackColor.ToArgb(),
                        "Exportkommandon har läsbar text och temats markeringsfärg");
                    sub.Close();savedMenu.Close();
                }
                Check(folderMenu.Items.OfType<ToolStripMenuItem>().Concat(filesMenu.Items.OfType<ToolStripMenuItem>())
                    .All(item=>item.Image!=null),"Ikoner på alla mapp- och filkommandon");
                Check(!tree.Nodes[0].Nodes.Cast<TreeNode>().Any(n=>Equals(n.Tag,root)),"Tom fysisk rot döljs efter omläsning");
                File.Copy(moved,renamed);
                RunPass(true);
                var rootNode=tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>Equals(n.Tag,root));
                void OpenFolderMenu(TreeNode node){
                    var click=new TreeNodeMouseClickEventArgs(node,MouseButtons.Right,1,8,8);
                    typeof(TreeView).GetMethod("OnNodeMouseClick",flags)!.Invoke(tree,[click]);
                }
                OpenFolderMenu(rootNode);
                var labelCommand=folderMenu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Döp om biblioteksmapp…");
                folderMenu.Close();
                using(var labelTimer=new System.Windows.Forms.Timer{Interval=50}){
                    labelTimer.Tick+=(_,_)=>{
                        var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Döp om biblioteksmapp");
                        if(dialog==null)return;
                        labelTimer.Stop();Find<TextBox>(dialog)!.Text="DJ-musik";dialog.DialogResult=DialogResult.OK;
                    };
                    labelTimer.Start();labelCommand.PerformClick();
                }
                rootNode=tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>Equals(n.Tag,root));
                Check(rootNode.Text=="DJ-musik" && Settings.Load(config).RootNames[root]=="DJ-musik" && Directory.Exists(root),"Biblioteksnamnet sparas med ursprunglig sökväg");
                Check(Member<ContextMenuStrip>("savedMenu").Items[0].Text=="Öppna dubletter…","Öppna dubletter visas före namnbyte");
                var remove=(ToolStripMenuItem)folderMenu.Items[^1];
                var nested=rootNode.Nodes.Add("Test"); nested.Tag=inner;
                OpenFolderMenu(nested);
                Check(!remove.Available && !folderMenu.Items[^2].Available,"Vanlig undermapp saknar borttagning");
                folderMenu.Close();
                foreach(bool yes in new[]{false,true}){
                    OpenFolderMenu(rootNode);
                    Check(remove.Available && folderMenu.Items[^2] is ToolStripSeparator && folderMenu.Items[^3].Text=="Döp om mapp på disken…","Ta bort mapp ligger under namnbyte och avskiljare");
                    folderMenu.Close();
                    using var answer=new System.Windows.Forms.Timer { Interval=60 };
                    answer.Tick+=(_,_)=>{
                        var dialog=GetLastActivePopup(form.Handle);
                        if(dialog==form.Handle || dialog==0)return;
                        answer.Stop();
                        PostMessage(dialog,0x111,yes?6:7,0);
                    };
                    answer.Start();
                    remove.PerformClick();
                    PumpUntil(()=>!Member<bool>("writing"));
                    Check(reopened.Paths("roots").Contains(root)!=yes,yes?"Ja avregistrerar biblioteksroten":"Nej behåller biblioteksroten");
                }
                using(var c=reopened.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",root);
                RunPass(true);
                using(var timer=new System.Windows.Forms.Timer{Interval=40}){
                    bool guided=false;
                    timer.Tick+=(_,_)=>{
                        var wizard=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Text=="Sök dubletter…");
                        if(wizard==null)return;
                        timer.Stop();
                        try{
                            var fields=Find<CheckedListBox>(wizard)!;
                            var next=FindNamed<Button>(wizard,"Nästa")!;
                            var scopes=Find<ComboBox>(wizard)!;
                            Check(scopes.Text==rootNode.Text,"Guiden erbjuder fysiska bibliotek");
                            Check(next.Height>=next.PreferredSize.Height,"Guidens knapp rymmer texten");
                            fields.SetItemChecked(fields.Items.IndexOf("Artist"),true);
                            Check(!next.Enabled,"Guiden kräver ett andra ID3-fält");
                            fields.SetItemChecked(fields.Items.IndexOf("Titel"),true);
                            next.PerformClick(); guided=next.Text=="Sök"; next.PerformClick();
                        }finally{wizard.Close();}
                    };
                    timer.Start();
                    rootNode=tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>Equals(n.Tag,root));
                    OpenFolderMenu(rootNode);folderMenu.Close();
                    folderMenu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Sök dubletter…").PerformClick();
                    PumpUntil(()=>grid.Columns.Contains("Dublettgrupp"));
                    Check(guided && tree.SelectedNode!.Text.StartsWith("Dublett sök"),"Guiden öppnar sin sparade virtuella mapp");
                }
                using(var gate=new ManualResetEventSlim()){
                    var save=typeof(Desk).GetMethod("SaveResult",flags)!;
                    var resultId=reopened.Views().Max(v=>v.Id);
                    var indicator=Member<Label>("savingResult");
                    try {
                        save.Invoke(form,[new Func<long>(()=>{gate.Wait();return resultId;})]);
                        Check(indicator.Visible && !form.UseWaitCursor && !grid.UseWaitCursor,"Bakgrundssökningen visar status med vanlig pekare");
                    } finally {gate.Set();}
                    PumpUntil(()=>!indicator.Visible);
                }
                typeof(Desk).GetMethod("StartScan",flags)!.Invoke(form,[false,true]);
                typeof(Desk).GetMethod("HandleScanCommand",flags)!.Invoke(form,null);
                PumpUntil(()=>!Member<bool>("scanning"));
                Check(Settings.Load(config).ScanPaused,"Paus sparas före stängning");
                var pin=Member<Button>("dockButton");pin.PerformClick();pin.PerformClick();
                var edge=Member<Button>("edge");var folders=Member<Panel>("folders");
                Check(edge.Visible && !folders.Visible,"Lossad mappanel lämnar en flik vid vänsterkanten");
                typeof(Control).GetMethod("OnMouseEnter",flags)!.Invoke(edge,[EventArgs.Empty]);
                Check(folders.Visible && folders.Left==edge.Right,"Muspekaren öppnar mappträdet ovanpå listan");
                pin.PerformClick();
                Check(!edge.Visible && folders.Visible && !Member<SplitContainer>("split").Panel1Collapsed,"Nålen dockar mappträdet igen");
                pin.PerformClick();
                } catch(Exception ex) { failure=ex; } finally { form.Close(); } });
                Application.Run(form);
                if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }
            using(var restored=new Desk(reopened,config)){
                Exception? failure=null;
                restored.Shown+=(_,_)=>restored.BeginInvoke(()=>{
                    try{
                        Check(Find<Button>(restored)!=null && Settings.Load(config).AutoHideFolders && ((Button)typeof(Desk).GetField("edge",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(restored)!).Visible,"Automatisk döljning återställs efter omstart");
                        var cmd=typeof(Desk).GetField("scanCommand",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                        Check(((Button)cmd.GetValue(restored)!).Text=="Återuppta skanning","Pausat läge återställt i nytt huvudfönster");
                        typeof(Desk).GetMethod("HandleScanCommand",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(restored,null);
                        var deadline=Environment.TickCount64+5000;
                        while(!((Button)cmd.GetValue(restored)!).Text.Contains("Skanna nu") && Environment.TickCount64<deadline){Application.DoEvents();Thread.Sleep(12);}
                        Check(!Settings.Load(config).ScanPaused && ((Button)cmd.GetValue(restored)!).Text.Contains("Skanna nu"),"Återupptagen skanning blir färdig");
                    }catch(Exception ex){failure=ex;}finally{restored.Close();}
                });
                Application.Run(restored);
                if(failure!=null)throw failure;
            }
            Check(!Settings.Load(config).BackgroundScan && Settings.Load(config).Dark && Settings.Load(config).Tab == 1 && Settings.Load(config).Columns.Any(c=>c.Name=="Album" && c.Hidden), "Sparade inställningar");
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(temp, true); }
        return 0;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetKeyboardState([System.Runtime.InteropServices.Out] byte[] keys);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetKeyboardState(byte[] keys);

    static Task<string> Answer(string title,int button,string? expectedText=null,bool requireDefaultOk=false)=>Task.Run(()=>{
        var deadline=Environment.TickCount64+20000;
        while(Environment.TickCount64<deadline){
            nint popup=0;
            while((popup=FindWindowEx(0,popup,"#32770",title))!=0){
                GetWindowThreadProcessId(popup,out uint pid);
                if(pid!=Environment.ProcessId || !IsWindowVisible(popup))continue;
                bool exact=expectedText!=null && FindWindowEx(popup,0,"Static",expectedText)!=0;
                Console.WriteLine("Testdialog: "+title);
                if(requireDefaultOk)exact &= ((long)SendMessage(popup,0x0400,0,0) & 0xffff)==1;
                if(button==1)PostMessage(popup,0x10,0,0);
                else PostMessage(popup,0x111,button,0);
                return exact?expectedText!:title;
            }
            Thread.Sleep(30);
        }
        throw new TimeoutException(title);
    });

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
        var tracks=db.GenreTracks();var counts=Library.GenreCounts(tracks);
        Check(Library.SuggestGenre(counts.Single(g=>g.Name=="Hosue"),counts) is {Name:"House",Count:2},"Bokstavsbyte föreslår den större genren");
        var first=Library.PreviewGenres(tracks,["Hosue"],"House").Single();
        Check(first.Path==rare && first.After=="House / Disco" && db.PreviewGenreUndo().Count==0,"Förhandsvisning bevarar övriga genrer");
        db.WriteGenreChange(first,"ett");
        var next=Library.PreviewGenres(db.GenreTracks(),["Disco"],"House").Single();
        Check(next.After=="House","Målgenren förekommer en gång efter sammanslagning");
        db.WriteGenreChange(next,"två");
        var reopened=new Library(Path.Combine(temp,"genres.sqlite"));
        var last=reopened.PreviewGenreUndo().Single();
        reopened.SetIndexedTag(rare,"Genre","Garage");
        try{reopened.WriteGenreChange(last,"");throw new Exception("Nyare genre skrevs över");}catch(IOException){}
        Check(reopened.PreviewGenreUndo().Single()==last,"Konflikt bevarar både ändringen och ångerhistoriken");
        reopened.SetIndexedTag(rare,"Genre","House");
        reopened.SetIndexedTag(rare,"Kommentar","Ny kommentar");
        reopened.WriteGenreChange(last,"");
        reopened.WriteGenreChange(reopened.PreviewGenreUndo().Single(),"");
        using(var audio=TagLib.File.Create(rare))
            Check(audio.Tag.Genres.SequenceEqual(["Hosue","Disco"]) && audio.Tag.Comment=="Ny kommentar" && reopened.PreviewGenreUndo().Count==0,
                "Två ångringar efter omstart återställer genre utan att skriva över andra taggar");

        reopened.SetIndexedTag(rare,"Genre"," Hosue  / Disco");
        string config=Path.Combine(temp,"genre-settings.json");new Settings{BackgroundScan=false,Dark=true}.Save(config);
        using var desk=new Desk(db,config);
        desk.Show();
        using var timer=new System.Windows.Forms.Timer{Interval=70};
        void WaitForPreview(ListBox source){
            long limit=Environment.TickCount64+5000;
            while(!source.Enabled && Environment.TickCount64<limit){Application.DoEvents();Thread.Sleep(5);}
            Check(source.Enabled,"Förhandsgranskningen slutfördes");
        }
        int appliedRow=-1;
        Task<string>? popup=null;
        string missingText="Filen finns inte: "+rare+"\n\nGenrelistan har uppdaterats.";
        int step=0;Exception? failure=null;long deadline=Environment.TickCount64+20000;
        timer.Tick+=(_,_)=>{
            var window=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Genre Cleanup");
            if(window==null)return;
            try{
                if(Environment.TickCount64>deadline)throw new TimeoutException("Genre Cleanup steg "+step);
                var source=Find<ListBox>(window)!;
                if(!source.Enabled)return;
                var target=Find<ComboBox>(window)!;
                var grid=Find<DataGridView>(window)!;
                if(step==0){
                    timer.Stop();
                    var filter=Find<TextBox>(window)!;
                    int totalGenres=source.Items.Count;
                    filter.Text="oUs";
                    Check(source.Items.Cast<Library.GenreCount>().Single().Name=="House" && target.Items.Count==2,
                        "Snabbfiltret söker mitt i källgenrens namn oberoende av skiftläge och lämnar målgenrerna kvar");
                    filter.Text="ingen träff";
                    Check(source.Items.Count==0 && !FindNamed<Button>(window,"Verkställ")!.Enabled,"Tomt filterresultat kan inte verkställas");
                    filter.Clear();
                    Check(source.Items.Count==totalGenres,"Tömt snabbfilter visar alla källgenrer igen");
                    Check(target.Items.Cast<string>().SequenceEqual(["Disco","House"]),"Målgenrer sorteras alfabetiskt");
                    target.SelectedIndex=1;
                    Check(target.Text=="House","Vald målgenre innehåller bara taggens namn");
                    source.SelectedItem=source.Items.Cast<Library.GenreCount>().Single(g=>g.Name==" Hosue ");
                    Check(window.WindowState==FormWindowState.Maximized && target.Text=="House" && !FindNamed<Button>(window,"Verkställ")!.Enabled,
                        "Maximerat genreverktyg föreslår mål och kräver förhandsvisning");
                    void DoubleClickGenre(){
                        int y=source.GetItemRectangle(source.SelectedIndex).Top+source.ItemHeight/2;
                        nint point=(y<<16)|8;
                        SendMessage(source.Handle,0x201,1,point);
                        SendMessage(source.Handle,0x202,0,point);
                        SendMessage(source.Handle,0x203,1,point);
                        SendMessage(source.Handle,0x202,0,point);
                    }
                    DoubleClickGenre();WaitForPreview(source);
                    Check(source.Focused && grid.Rows.Count==1 && db.PreviewGenreUndo().Count==0,"Dubbelklick förhandsgranskar och behåller fokus i genrelistan");
                    void Press(Keys key){
                        PostMessage(source.Handle,0x100,(nint)key,0);
                        PostMessage(source.Handle,0x101,(nint)key,0);
                        Application.DoEvents();
                    }
                    int original=source.SelectedIndex;
                    Press(Keys.Down);
                    Check(source.SelectedIndex==original+1 && grid.Rows.Count==0 && !FindNamed<Button>(window,"Verkställ")!.Enabled,
                        "Pil ned bläddrar och tömmer förhandsvisningen");
                    Press(Keys.Up);Press(Keys.Enter);WaitForPreview(source);
                    Check(source.SelectedIndex==original && source.Focused && grid.Rows.Count==1 && db.PreviewGenreUndo().Count==0,
                        "Pil upp och första Enter förhandsgranskar utan att skriva");
                    target.Text="Garage";
                    Check(grid.Rows.Count==0 && !FindNamed<Button>(window,"Verkställ")!.Enabled,"Ändrad målgenre kräver ny förhandsgranskning");
                    target.Text="House";
                    DoubleClickGenre();WaitForPreview(source);
                    var quotes=FindNamed<CheckBox>(window,"Visa med citat")!;
                    Check(quotes.Checked && source.GetItemText(source.SelectedItem)=="\" Hosue \" (1) → \"House\" (2)" &&
                        Equals(grid.Rows[0].Cells[2].FormattedValue,"\" Hosue \" / \"Disco\""),"Citat visar inledande och avslutande blanksteg per genre");
                    quotes.Checked=false;
                    Check(source.SelectedIndices.Count==1 && Equals(grid.Rows[0].Cells[2].FormattedValue," Hosue  / Disco") &&
                        FindNamed<Button>(window,"Verkställ")!.Enabled,"Visningsbytet behåller urvalet och förhandsvisningen");
                    var bar=Find<ProgressBar>(window)!;
                    var inactive=FindNamed<Button>(window,"Avbryt")!;
                    using(var bitmap=new Bitmap(inactive.Width,inactive.Height)){
                        inactive.DrawToBitmap(bitmap,inactive.ClientRectangle);
                        int legiblePixels=0;
                        for(int y=4;y<bitmap.Height-4;y++)
                            for(int x=4;x<bitmap.Width-4;x++)
                                if(bitmap.GetPixel(x,y).GetBrightness()>0.48f)legiblePixels++;
                        Check(!inactive.Enabled && legiblePixels>10,"Inaktiv knapp har läsbar text i mörkt tema");
                    }
                    using(var bitmap=new Bitmap(target.Width,target.Height)){
                        target.DrawToBitmap(bitmap,target.ClientRectangle);
                        Check(bitmap.GetPixel(bitmap.Width-6,5).GetBrightness()<0.4f,"Målgenrens pilknapp ritas mörk");
                    }
                    using(var bitmap=new Bitmap(bar.Width,bar.Height)){
                        bar.DrawToBitmap(bitmap,bar.ClientRectangle);
                        Check(bitmap.GetPixel(bar.Width/2,bar.Height/2).GetBrightness()<0.4f,"Tom förloppsindikator ritas mörk");
                    }
                    appliedRow=source.SelectedIndex;
                    PostMessage(source.Handle,0x100,(nint)Keys.Enter,0);
                    PostMessage(source.Handle,0x101,(nint)Keys.Enter,0);
                    timer.Start();
                }else if(step==1){
                    Check(source.Focused && source.SelectedIndex==appliedRow && grid.Rows.Count==0 &&
                        !FindNamed<Button>(window,"Verkställ")!.Enabled,"Verkställ lämnar fokus på samma rad i den uppdaterade genrelistan");
                    FindNamed<Button>(window,"Förhandsgranska ångring")!.PerformClick();
                    Check(grid.Rows.Count==1 && db.PreviewGenreUndo().Count==1,"Ångring visar egen förhandsvisning");
                    FindNamed<Button>(window,"Ångra visade ändringar")!.PerformClick();
                }else if(step==2){
                    Check(db.PreviewGenreUndo().Count==0 && db.GenreTracks().Single(t=>t.Path==rare).Genre==" Hosue  / Disco","Genreverktyget verkställer och ångrar");
                    source.SelectedIndex=source.Items.Count-1;
                    appliedRow=source.SelectedIndex;
                    target.Text="Disco";
                    timer.Stop();FindNamed<Button>(window,"Förhandsgranska")!.PerformClick();WaitForPreview(source);timer.Start();
                    FindNamed<Button>(window,"Verkställ")!.PerformClick();
                }else if(step==3){
                    Check(source.Items.Count<=appliedRow && source.SelectedIndex==source.Items.Count-1 && source.Focused,
                        "När sista raden försvinner markeras sista kvarvarande genre");
                    var deleted=db.GenreTracks().Single(t=>t.Path==rare);
                    var genre=deleted.Genre.Split(" / ")[0];
                    source.SelectedItem=source.Items.Cast<Library.GenreCount>().Single(g=>g.Name==genre);
                    target.Text="Regressionstest";
                    File.Delete(rare);
                    popup=Answer("Genre Cleanup – uppdaterad genrelista",1,missingText,requireDefaultOk:true);
                    FindNamed<Button>(window,"Förhandsgranska")!.PerformClick();
                }else{
                    Check(popup!.GetAwaiter().GetResult()==missingText && db.GenreTracks().All(t=>t.Path!=rare) &&
                        grid.Rows.Count==0 && !FindNamed<Button>(window,"Verkställ")!.Enabled,
                        "Saknad fil ger OK-dialog med sökväg, uppdaterar genreindex och tömmer förhandsvisningen");
                    timer.Stop();window.Close();
                }
                step++;
            }catch(Exception ex){failure=ex;timer.Stop();window.Close();}
        };
        timer.Start();
        typeof(Desk).GetMethod("OpenGenreCleanup",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(desk,null);
        if(failure!=null)throw failure;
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
        db.WriteGenreChange(cleanSoul,"soul");
        Check(db.PreviewGenreUndo(Library.BuildQuery(sub,true,[])).Count==0,"Ångring visar endast ändringar inom vald källa");
        void CheckSavedGenres(string soul){
            using var audio=TagLib.File.Create(multi);
            var tag=(TagLib.Id3v2.Tag)audio.GetTag(TagLib.TagTypes.Id3v2,false);
            Check(tag.Version==3 && tag.Genres.SequenceEqual([soul,"Funk"," Disco"]) &&
                db.GenreTracks().Single(t=>t.Path==multi).Genre==string.Join(" / ",tag.Genres),
                "Verkställ och ångring bevarar övriga genrer exakt i MP3 och SQLite: ["+soul+"]");
        }
        CheckSavedGenres("Soul");
        db.WriteGenreChange(db.PreviewGenreUndo().Single(),"");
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
        using(var c=db.Open())Library.Exec(c,"INSERT INTO roots VALUES($p0)",root);
        new Scanner(db).Run(root,default);
        long parent=db.NewCollection("Export"),child=db.NewCollection("Del",parent);
        db.CollectionFiles(parent,[first],true);db.CollectionFiles(child,[first,second],true);
        long search=db.SaveSearch(Library.BuildQuery(secondDir,false,[]));
        string playlist=Path.Combine(temp,"set.m3u"),csv=Path.Combine(temp,"taggar.csv");
        LibraryExport.Run(db,search,true,ExportFormat.M3u,playlist);
        Check(File.ReadAllLines(playlist).SequenceEqual(["#EXTM3U",second]),"Sparad sökning exporterar enbart sina träffar");
        LibraryExport.Run(db,parent,false,ExportFormat.Csv,csv);
        Check(File.ReadAllText(csv).Contains("Text med \"\"citat\"\", och radbrytning\nrad två") && File.ReadAllText(csv).Contains("\"Energi\""),"CSV bevarar taggar, citattecken och radbrytningar");
        var target=Directory.CreateDirectory(Path.Combine(temp,"platt")).FullName;
        var result=LibraryExport.Run(db,parent,false,ExportFormat.Copy,target);
        var files=Directory.GetFiles(target);
        Check(result.Exported==2 && files.Length==2 && File.Exists(Path.Combine(target,"Låt (2).mp3"))
            && files.Select(f=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f)))).ToHashSet()
                .SetEquals(new[]{first,second}.Select(f=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))))),"Platt kopiering bevarar båda filernas innehåll vid namnkrock");
        File.Delete(second);new Scanner(db).Run(root,default);
        result=LibraryExport.Run(db,parent,false,ExportFormat.M3u,playlist);
        Check(result.Skipped==1 && File.ReadAllLines(playlist).SequenceEqual(["#EXTM3U",first]),"M3U hoppar över död länk och tar med varje sökväg en gång");
        using var desk=new Desk(db,Path.Combine(temp,"export-settings.json"));
        var show=typeof(Desk).GetMethod("ShowExportResult",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        foreach(var choice in new[]{DialogResult.Yes,DialogResult.No}){
            var answer=Answer("M3U-export klar",(int)choice);
            bool open=(bool)show.Invoke(desk,[result,ExportFormat.M3u,playlist])!;
            answer.GetAwaiter().GetResult();
            Check(open==(choice==DialogResult.Yes),"M3U-export med överhoppad fil respekterar "+choice);
        }
        foreach(var format in new[]{ExportFormat.Csv,ExportFormat.Copy})
            Check(!(bool)show.Invoke(desk,[new LibraryExport.Result(2,0,null),format,target])!,format+" erbjuder ingen spelarstart");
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
        using var desk=new Desk(db,config);desk.Show();Application.DoEvents();
        var tree=Find<TreeView>(desk)!;
        Check(tree.Nodes[0].Text=="Alla Bibliotek","Gemensam rot i biblioteksträdet");
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        void Drop(string name,DragDropEffects expected){
            tree.ExpandAll();var target=name=="Alla Bibliotek"?tree.Nodes[0]:tree.Nodes[0].Nodes.Cast<TreeNode>().SelectMany(n=>n.Nodes.Cast<TreeNode>().Append(n)).Single(n=>n.Text==name);
            target.EnsureVisible();
            Point point=tree.PointToScreen(new Point(tree.ClientSize.Width-4,target.Bounds.Top+2));
            var e=new DragEventArgs(new DataObject("MyLibrary.CollectionDrag","MyLibrary"),0,point.X,point.Y,
                DragDropEffects.Link|DragDropEffects.Move,DragDropEffects.None);
            typeof(Control).GetMethod("OnDragOver",flags)!.Invoke(tree,[e]);
            Check(e.Effect==expected,"Släppmål använder "+expected);
            var field=typeof(Desk).GetField("dropTarget",flags)!;
            Check(Equals(field.GetValue(desk),expected==DragDropEffects.None?null:target),"Bara giltig målrad får släppmarkering");
            if(expected==DragDropEffects.Link){
                var settings=(Settings)typeof(Desk).GetField("state",flags)!.GetValue(desk)!;
                foreach(bool dark in new[]{false,true}){
                    settings.Dark=dark;
                    typeof(Desk).GetMethod("Theme",flags)!.Invoke(desk,null);
                    using var bitmap=new Bitmap(tree.Width,tree.Height);
                    tree.DrawToBitmap(bitmap,tree.ClientRectangle);
                    var color=dark?Color.FromArgb(28,95,75):Color.FromArgb(11,108,77);
                    Check(bitmap.GetPixel(tree.ClientSize.Width-4,target.Bounds.Top+2).ToArgb()==color.ToArgb(),"Synlig målrad i "+(dark?"mörkt":"ljust")+" tema");
                }
            }
            typeof(Control).GetMethod("OnDragDrop",flags)!.Invoke(tree,[e]);
            Check(field.GetValue(desk)==null,"Släppmarkeringen rensas");
        }
        var grid=Find<DataGridView>(desk)!;
        long deadline=Environment.TickCount64+5000;
        while(grid.Rows.Count<3 && Environment.TickCount64<deadline){Application.DoEvents();Thread.Sleep(10);}
        void ClickRow(int index,Keys modifier){
            var rect=grid.GetCellDisplayRectangle(0,index,true);
            byte[] oldKeys=new byte[256];
            if(!GetKeyboardState(oldKeys))throw new Exception("Kunde inte läsa testtrådens tangentstatus");
            var keys=(byte[])oldKeys.Clone();
            if(modifier!=Keys.None)keys[(int)modifier]=0x80;
            if(!SetKeyboardState(keys))throw new Exception("Kunde inte sätta testtrådens tangentstatus");
            try{
                var click=new MouseEventArgs(MouseButtons.Left,1,rect.Left+4,rect.Top+4,0);
                grid.GetType().GetMethod("OnMouseDown",flags)!.Invoke(grid,[click]);
                grid.GetType().GetMethod("OnMouseUp",flags)!.Invoke(grid,[click]);
            }finally{SetKeyboardState(oldKeys);}
        }
        ClickRow(0,Keys.None);ClickRow(2,Keys.ShiftKey);
        Check(grid.SelectedRows.Count==3,$"Skift+klick markerar ett sammanhängande intervall ({grid.SelectedRows.Count} rader)");
        int excluded=grid.Rows.Cast<DataGridViewRow>().Single(r=>Equals(r.Cells["Filnamn"].Value,"unselected.mp3")).Index;
        ClickRow(excluded,Keys.ControlKey);
        Check(grid.SelectedRows.Count==2,"Ctrl+klick växlar en rad utan att tömma urvalet");
        var cell=grid.GetCellDisplayRectangle(0,grid.SelectedRows[0].Index,true);
        grid.GetType().GetMethod("OnMouseDown",flags)!.Invoke(grid,[new MouseEventArgs(MouseButtons.Left,1,cell.Left+4,cell.Top+4,0)]);
        var captured=(string[])typeof(Desk).GetField("dragTracks",flags)!.GetValue(desk)!;
        Check(captured.ToHashSet().SetEquals([path,second]),"Tryck på markerad rad behåller båda filerna för länkning");

        Drop("Child",DragDropEffects.Link);
        grid.GetType().GetMethod("OnMouseUp",flags)!.Invoke(grid,[new MouseEventArgs(MouseButtons.Left,1,cell.Left+4,cell.Top+4,0)]);
        DragFolder(tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>n.Text=="A").Nodes[0],"B","Child");
        Check(db.Query(Library.BuildQuery("",true,[],collection:b)).Rows.Count==2 &&
            db.Query(Library.BuildQuery("",true,[],collection:a)).Rows.Count==0 && File.Exists(path),"Flyttad mapp behåller fillänken och musikfilen");
        void DragFolder(TreeNode source,string target,string? invalid=null){
            void DropFolder(object? sender,QueryContinueDragEventArgs e){
                e.Action=DragAction.Cancel;
                if(invalid!=null)Drop(invalid,DragDropEffects.None);
                Drop(target,DragDropEffects.Move);
            }
            tree.QueryContinueDrag+=DropFolder;
            try{
                // Wake the native drag loop even when there is no physical mouse input.
                PostMessage(tree.Handle,0x0200,0,0);
                typeof(TreeView).GetMethod("OnItemDrag",flags)!.Invoke(tree,[new ItemDragEventArgs(MouseButtons.Left,source)]);
            }finally{tree.QueryContinueDrag-=DropFolder;}
        }
        DragFolder(tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>n.Text=="B"),"Destination","Child");
        Check(tree.SelectedNode?.Parent?.Text=="Destination" && db.Collections().Single(n=>n.Id==b).ParentId==destination &&
            db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==2,"Eget bibliotek flyttas med undermapp och fillänkar");
        DragFolder(tree.SelectedNode!,"Alla Bibliotek");
        Check(db.Collections().Single(n=>n.Id==b).ParentId==null,"Egen mapp blir eget bibliotek igen");
        DragFolder(tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Pump up the jam"),"Destination");
        long pump=db.Collections().Single(n=>n.Name=="Pump up the jam").Id;
        Check(db.Collections().Single(n=>n.Id==pump).ParentId==destination && tree.SelectedNode!.Parent!.Text=="Destination" &&
            tree.SelectedNode.Nodes.Count==1 && db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==3 &&
            db.Query(Library.BuildQuery("",false,[],collection:destination)).Rows.Count==0,"Sparat resultat och dess ursprungsgren följer med till biblioteket");
        DragFolder(tree.SelectedNode!,"Alla Bibliotek");
        Check(db.Collections().Single(n=>n.Id==pump).ParentId==null && tree.SelectedNode!.Parent==tree.Nodes[0] &&
            tree.SelectedNode.Nodes.Count==1 && db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==0,
            "Pump up the jam återgår till Alla Bibliotek med sitt sparade resultat");
        var pumpNode=tree.SelectedNode!;
        Check(pumpNode.Nodes[0].Text=="Single and EP","Den ursprungliga biblioteksetiketten bevaras");
        DragFolder(pumpNode.Nodes[0],"Destination");
        Check(db.Query(Library.BuildQuery("",true,[],collection:pump)).Rows.Count==0 &&
            db.Query(Library.BuildQuery("",true,[],collection:destination)).Rows.Count==3,"Single and EP kan flyttas separat med exakt sökträffarna");
        DragFolder(tree.SelectedNode!,"Pump up the jam");
        desk.BeginInvoke(()=>{
            var dialog=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="Ny mapp");
            Find<TextBox>(dialog)!.Text="Favoriter";
            dialog.DialogResult=DialogResult.OK;
        });
        typeof(Desk).GetMethod("CreateCollection",flags)!.Invoke(desk,[pump]);
        Check(tree.SelectedNode!.Text=="Favoriter" && tree.SelectedNode.Parent!.Text=="Pump up the jam",
            "Ny mapp skapas i ett tidigare sparat sökresultat");
        long fresh=db.SaveSearchLibrary(Library.BuildQuery("",true,[],[second]),new Dictionary<string,string>{{dir,"Single and EP"}});
        Check(db.Collections().Single(n=>n.ParentId==fresh).Name=="Single and EP" &&
            db.Query(Library.BuildQuery("",true,[],collection:fresh)).Rows.Count==1 && db.MigrateSearchLibraries(new Dictionary<string,string>()).Count==0,
            "Ny sökning sparas som eget bibliotek med enbart träffarna och upprepad migrering är tom");
        desk.Close();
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
        using(var repairDesk=new Desk(db,config)){
            repairDesk.Show();Application.DoEvents();
            using var timer=new System.Windows.Forms.Timer{Interval=50};
            int step=0; Exception? failure=null;
            long timeout=Environment.TickCount64+8000;
            timer.Tick+=(_,_)=>{
                var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Reparera döda länkar");
                if(dialog==null)return;
                try{
                    if(Environment.TickCount64>timeout)throw new TimeoutException("Länkreparationens förhandsgranskning uteblev.");
                    var controls=dialog.Controls.OfType<TableLayoutPanel>().Single().Controls.Cast<Control>().ToList();
                    var buttons=controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>();
                    var hits=controls.OfType<CheckedListBox>().Single(c=>!c.MultiColumn);
                    if(step==0){
                        controls.OfType<ComboBox>().Single(c=>c.Items.Contains("Titel + Album")).SelectedItem="Titel + Album";
                        step=1;buttons.Single(b=>b.Text=="Förhandsgranska").PerformClick();
                    }else if(hits.Items.Count==2){
                        Check(hits.CheckedItems.Count==0,"Flera reparationsträffar kräver eget val");
                        hits.SetItemChecked(0,true);hits.SetItemChecked(1,true);
                        buttons.Single(b=>b.Text=="Reparera markerade").PerformClick();
                        timer.Stop();dialog.Close();
                    }
                }catch(Exception ex){failure=ex;timer.Stop();dialog.Close();}
            };
            timer.Start();
            typeof(Desk).GetMethod("OpenLinkRepair",flags)!.Invoke(repairDesk,[b,path]);
            if(failure!=null)throw failure;
            repairDesk.Close();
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
        using var desk=new Desk(db,config);desk.Show();Application.DoEvents();
        var tree=Find<TreeView>(desk)!;tree.ExpandAll();
        var top=tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>n.Text=="ZipDJ-bibliotek");
        var within=tree.Nodes[0].Nodes.Cast<TreeNode>().Single(n=>n.Text=="Dropbox").Nodes[0].Nodes[0];
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var menu=(ContextMenuStrip)typeof(Desk).GetField("folderMenu",flags)!.GetValue(desk)!;
        foreach(var node in new[]{top,within}){
            Check(node.ToolTipText==nested && node.Nodes[0].Text=="House","Samma fysiska underträd i båda biblioteken");
            var click=new TreeNodeMouseClickEventArgs(node,MouseButtons.Right,1,5,5);
            typeof(TreeView).GetMethod("OnNodeMouseClick",flags)!.Invoke(tree,[click]);
            Check(menu.Items[^1].Available==(node==top) && Equals(typeof(Desk).GetField("menuFolder",flags)!.GetValue(desk),nested),"Mappmenyn använder fysisk sökväg och rätt rotbehörighet");
            menu.Close();
            var query=(Library.SearchQuery)typeof(Desk).GetMethod("CurrentQuery",flags)!.Invoke(desk,[null,false])!;
            Check(db.Query(query).Rows.Count==1 && query.Parameters["$dir"]==nested,"Båda grenarna söker i ZipDJ");
        }
        desk.Close();
        using var reopened=new Desk(db,config);reopened.Show();Application.DoEvents();
        var selected=Find<TreeView>(reopened)!.SelectedNode!;
        Check(selected.Text=="ZipDJ" && selected.Parent!.Text=="Musik 2026","Vald fysisk gren återställs efter omstart");
        reopened.Close();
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
        using var desk=new Desk(db,settings);
        desk.Show();
        void Wait(Func<bool> ready) {
            var end=Environment.TickCount64+10000;
            while(!ready() && Environment.TickCount64<end){ Application.DoEvents(); Thread.Sleep(10); }
            if(!ready())throw new TimeoutException("Mappkö eller databasvy blev inte klar");
        }
        var grid=Find<DataGridView>(desk)!;
        Wait(()=>grid.DataSource!=null);
        Check(db.Query(root,false,[]).Rows.Count==0,"Val av biblioteksrot startar ingen deltaskanning");
        var tree=Find<TreeView>(desk)!;
        var branch=tree.SelectedNode!;
        bool sawCache=false;
        grid.DataBindingComplete+=(_,_)=>{
            if(Equals(tree.SelectedNode?.Tag,dirs[^1]) && grid.Rows.Count==1 &&
                Equals(grid.Rows[0].Cells["Filnamn"].Value,"index.mp3"))sawCache=true;
        };
        foreach(string dir in dirs) tree.SelectedNode=branch.Nodes.Cast<TreeNode>().Single(n=>Equals(n.Tag,dir));
        Wait(()=>db.Query(dirs[2],false,[]).Rows.Count==2 && grid.Rows.Count==2);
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
        void SelectFolder(string path)=>tree.SelectedNode=tree.Nodes[0].Nodes[0].Nodes.Cast<TreeNode>().Single(n=>Equals(n.Tag,path));
        try {
            SelectFolder(dirs[0]);Wait(()=>reading.IsSet);
            SelectFolder(dirs[1]);
        } finally { release.Set(); }
        Wait(()=>db.Query(dirs[0],false,[]).Rows.Count==2 && grid.Rows.Count==2);
        var reads=order.ToList();
        Check(reads.IndexOf(second)>0 && reads.LastIndexOf(first)>reads.IndexOf(second) &&
            Equals(grid.Rows[0].Cells["Sökväg"].Value,Path.Combine(dirs[1],"index.mp3")),
            "Pågående läsning lämnar företräde och återupptas efter den nya mappen");
        SelectFolder(dirs[^1]);Wait(()=>grid.Rows.Count>0 && Equals(grid.Rows[0].Cells["Sökväg"].Value,Path.Combine(dirs[^1],"index.mp3")));
        FindNamed<CheckBox>(desk,"Bakgrundsskanning")!.Checked=false;
        File.Copy(sample,Path.Combine(dirs[^1],"fem.mp3"));
        var key=Message.Create(desk.Handle,0x100,(nint)Keys.F5,0);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(Desk).GetMethod("ProcessCmdKey",flags)!.Invoke(desk,[key,Keys.F5]);
        Wait(()=>grid.Rows.Count==3);
        Check(db.Query(dirs[^1],false,[]).Rows.Count==3,"F5 läser om vald mapp med bakgrundsskanning av");
        desk.Close();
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
        using var owner=new Form();
        owner.Show();
        var progressType=typeof(Desk).Assembly.GetType("MyLibrary.UI.RecycleProgress")!;
        void RunProgress(Library.DuplicateFile[] batch,bool fail){
            var paths=batch.Select(f=>f.Path).ToArray();
            Action<int,nint> move=(i,handle)=>{
                Check(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA,"Skalflytt på STA-tråd");
                owner.Invoke(()=>{
                    var progress=(Form)Control.FromHandle(handle)!;
                    var bar=Find<ProgressBar>(progress)!;
                    Check(progress.Modal && bar.Value==i && bar.Maximum==paths.Length &&
                        FindNamed<Label>(progress,paths[i])!=null,"Modal dialog visar aktuell fil och färdiga flyttar");
                });
                if(fail && i==1)throw new IOException("Testfel");
                reopened.RecycleDuplicate(view,1,batch[i],Recycle);
            };
            using var progress=(Form)Activator.CreateInstance(progressType,owner,paths,move)!;
            progress.ShowDialog(owner);
            Check((int)progressType.GetProperty("Completed")!.GetValue(progress)! ==(fail?1:batch.Length)
                && (fail?progressType.GetProperty("Error")!.GetValue(progress) is IOException:progressType.GetProperty("Error")!.GetValue(progress)==null),
                "Förloppsdialogen stängs med korrekt antal efter flytt eller fel");
        }
        var remaining=group.Where(f=>f.Path!=wav).ToArray();
        RunProgress(remaining,true);
        RunProgress(remaining.Skip(1).ToArray(),false);
        Check(reopened.Query(Library.BuildQuery("",true,[],viewId:view,groups:true)).Rows.Count==0 && Directory.GetFiles(trash).Length==4,"Helt markerad grupp kan flyttas och försvinner från den virtuella mappen");
    }
    static void CheckReview(Library db,long view,string config)
    {
        using var owner=new Desk(db,config);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        using var timer=new System.Windows.Forms.Timer{Interval=50};
        Exception? failure=null;
        timer.Tick+=(_,_)=>{
            var form=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Granska dubletter");
            if(form==null)return;
            timer.Stop();
            try{
                var list=Find<ListView>(form)!;
                Check(list.Items.Count==6 && list.Groups.Count==2,"Dublettfönstret läser hela resultatet");
                var groupTable=((System.Data.DataRow)list.Items[0].Tag!).Table;
                Check(groupTable.Columns.Cast<System.Data.DataColumn>().All(c=>list.Columns.ContainsKey(c.ColumnName)),"Alla sökresultatets kolumner finns i dublettfönstret");
                var header=SendMessage(list.Handle,0x101F,0,0);
                SendMessage(header,0x0204,2,0x00080008);SendMessage(header,0x0205,0,0x00080008);
                Application.DoEvents();
                ContextMenuStrip? chooser=null;
                EnumThreadWindows(GetCurrentThreadId(),(window,_)=>{
                    if(Control.FromHandle(window) is ContextMenuStrip {Visible:true} m)chooser=m;
                    return true;
                },0);
                Check(chooser?.Items.OfType<ToolStripMenuItem>().Any(i=>i.Text=="Längd")==true,"Högerklick på riktig kolumnrubrik öppnar kolumnväljaren");
                chooser!.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Kommentar").PerformClick();
                chooser.Close();
                Check(list.Columns["Kommentar"]!.Width==0,"Kolumnen döljs i dublettfönstret");
                var format=typeof(Desk).Assembly.GetType("MyLibrary.UI.MediaColumns")!.GetMethod("Format",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
                string Show(string field,long n)=>(string)format.Invoke(null,[field,n])!;
                Check(Show("Längd",363)=="6:03" && Show("Längd",3782)=="1:03:02" && Show("Längd",9)=="09"
                    && Show("Storlek",1023)==$"{1023:N0} B" && Show("Storlek",1024)==$"{1:N1} kB" && Show("Storlek",1048576)==$"{1:N1} MB","Dynamisk visning av speltid och storlek");
                var previousCulture=System.Globalization.CultureInfo.CurrentCulture;
                try{
                    var custom=(System.Globalization.CultureInfo)previousCulture.Clone();
                    custom.NumberFormat.NumberDecimalSeparator=",";custom.NumberFormat.NumberGroupSeparator=" ";
                    custom.NumberFormat.NumberGroupSizes=[3];System.Globalization.CultureInfo.CurrentCulture=custom;
                    Check(Show("Storlek",1294467072)=="1 234,5 MB" && Show("Storlek",1536)=="1,5 kB","Windows talformat och en decimal");
                }finally{System.Globalization.CultureInfo.CurrentCulture=previousCulture;}
                foreach(var name in new[]{"Storlek","Längd"}){
                    typeof(ListView).GetMethod("OnColumnClick",flags)!.Invoke(list,[new ColumnClickEventArgs(list.Columns[name]!.Index)]);
                    var low=groupTable.NewRow();low[name]=9L;var high=groupTable.NewRow();high[name]=1000L;
                    Check(list.ListViewItemSorter!.Compare(new ListViewItem(){Tag=low},new ListViewItem(){Tag=high})<0,"Numerisk dublettsortering "+name);
                }
                list.Focus();list.Items[0].Selected=true;
                PostMessage(list.Handle,0x100,(nint)Keys.Space,0);Application.DoEvents();
                Check(list.Items[0].Text.Contains("Markerad"),"Mellanslag markerar filraden");
                var menu=list.ContextMenuStrip!;
                Check(menu.Items.OfType<ToolStripMenuItem>().All(i=>i.Image!=null),"Dublettfönstrets egna meny har ikoner");
                menu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Ångra markering").PerformClick();
                Check(list.Items[0].Text=="","Ångra avmarkerar");
                using var searchTimer=new System.Windows.Forms.Timer{Interval=40};
                searchTimer.Tick+=(_,_)=>{
                    var search=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Sök och markera dubletter");
                    if(search==null)return;
                    searchTimer.Stop();
                    try{
                        Find<ComboBox>(search)!.SelectedItem="Filnamn";
                        Find<CheckBox>(search)!.Checked=true;
                        Find<TextBox>(search)!.Text="^(nested|sibling)";
                        FindNamed<Button>(search,"Förhandsgranska")!.PerformClick();
                        Check(Find<ListBox>(search)!.Items.Count==2,"Regex förhandsgranskar två filer");
                        FindNamed<Button>(search,"Verkställ")!.PerformClick();
                    }catch(Exception ex){failure=ex;search.Close();}
                };
                searchTimer.Start();FindNamed<Button>(form,"Sök och markera…")!.PerformClick();
                if(failure!=null)throw failure;
                Check(list.Items.Cast<ListViewItem>().Count(i=>i.Text.Contains("Markerad"))==2,"Sökningen markerar alla förhandsgranskade filer");
                using var minusTimer=new System.Windows.Forms.Timer{Interval=40};
                minusTimer.Tick+=(_,_)=>{
                    var search=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Sök och markera dubletter");
                    if(search==null)return;
                    minusTimer.Stop();
                    try{
                        Check(FindNamed<ComboBox>(search,"Ta bort markering")!=null,"Minus öppnar borttagning av markeringar");
                        Find<ComboBox>(search)!.SelectedItem="Filnamn";Find<TextBox>(search)!.Text="nested";
                        FindNamed<Button>(search,"Förhandsgranska")!.PerformClick();
                        Check(FindNamed<Button>(search,"Verkställ")!.Enabled,"Förhandsgranskning för avmarkering");
                        FindNamed<Button>(search,"Verkställ")!.PerformClick();
                    }catch(Exception ex){failure=ex;search.Close();}
                };
                minusTimer.Start();PostMessage(list.Handle,0x100,(nint)Keys.Subtract,0);Application.DoEvents();
                if(failure!=null)throw failure;
                Check(list.Items.Cast<ListViewItem>().Count(i=>i.Text.Contains("Markerad"))==1,"Borttagning bevarar övriga markeringar");
                FindNamed<Button>(form,"Ångra markering")!.PerformClick();
                Check(list.Items.Cast<ListViewItem>().Count(i=>i.Text.Contains("Markerad"))==2,"Ångra återställer borttagna markeringar");
                FindNamed<Button>(form,"Ångra markering")!.PerformClick();
                Check(list.Items.Cast<ListViewItem>().All(i=>i.Text==""),"Ångra återställer hela sökomgången");
                var pair=list.Groups.Cast<ListViewGroup>().Single(g=>g.Items.Count==2);
                long groupNumber=(long)((System.Data.DataRow)pair.Items[0].Tag!)["Dublettgrupp"];
                string expectedWarning=$"Alla filer i grupp {groupNumber} är markerade.";
                Task<string>? warning=null;
                for(int pass=0;pass<2;pass++){
                    string target=((System.Data.DataRow)pair.Items[pass].Tag!)["Sökväg"].ToString()!;
                    using var pathTimer=new System.Windows.Forms.Timer{Interval=50};
                    pathTimer.Tick+=(_,_)=>{
                        var search=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Sök och markera dubletter");
                        if(search==null)return;
                        pathTimer.Stop();
                        try{
                            var field=Find<ComboBox>(search)!;var input=Find<TextBox>(search)!;
                            if(pass==0){
                                field.Focus();field.SelectedItem="Sökväg";
                                typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",flags)!.Invoke(field,[EventArgs.Empty]);
                                Application.DoEvents();
                                Find<CheckBox>(search)!.Checked=false;
                            }
                            Check(field.Text=="Sökväg" && input.Focused && input.Text=="","Sökväg förvald och tom sökruta har fokus");
                            input.SelectedText=target;
                            PostMessage(input.Handle,0x100,(nint)Keys.Enter,0);Application.DoEvents();
                            Check(Find<ListBox>(search)!.Items.Count==1 && FindNamed<Button>(search,"Verkställ")!.Focused,"Första Enter förhandsgranskar sökvägen");
                            PostMessage(FindNamed<Button>(search,"Verkställ")!.Handle,0x100,(nint)Keys.Enter,0);
                            PostMessage(FindNamed<Button>(search,"Verkställ")!.Handle,0x101,(nint)Keys.Enter,0);
                            Application.DoEvents();
                            Check(search.DialogResult==DialogResult.OK,"Andra Enter verkställer");
                        }catch(Exception ex){failure=ex;search.Close();}
                    };
                    if(pass==1)warning=Answer("Helt markerade grupper",1,expectedWarning);
                    pathTimer.Start();PostMessage(list.Handle,0x100,(nint)Keys.Add,0);Application.DoEvents();
                    if(failure!=null)throw failure;
                    Check(list.Items.Cast<ListViewItem>().Count(i=>i.Text.Contains("Markerad"))==pass+1,"Upprepad plussökning behåller markeringarna");
                }
                Check(warning!.GetAwaiter().GetResult()==expectedWarning,"Sökningen varnar med rätt gruppnummer");
                var first=Answer("Granska dubletter",6);
                var second=Answer("Bekräfta flytt av hela grupper",7);
                FindNamed<Button>(form,"Till papperskorgen (2)…")!.PerformClick();
                Task.WaitAll(first,second);
                Check(first.IsCompletedSuccessfully && second.IsCompletedSuccessfully && pair.Items.Cast<ListViewItem>().All(i=>i.Text.Contains("Markerad") &&
                    File.Exists((string)((System.Data.DataRow)i.Tag!)["Sökväg"])),"Nej i extra bekräftelse behåller filerna och markeringarna");
                list.Columns["Titel"]!.Width=193;
            }catch(Exception ex){failure=ex;}finally{form.Close();}
        };
        timer.Start();typeof(Desk).GetMethod("ReviewDuplicateGroup",flags)!.Invoke(owner,[view,1L]);
        if(failure!=null)throw failure;
        var settings=Settings.Load(config);
        Check(!settings.DuplicateBounds.IsEmpty && settings.DuplicateColumns.Single(c=>c.Name=="Titel").Width==193 && settings.DuplicateColumns.Single(c=>c.Name=="Kommentar").Hidden,"Dublettfönstret sparar layout");
        using var reopened=new Desk(db,config);
        using var inspect=new System.Windows.Forms.Timer{Interval=50};
        bool restored=false;
        inspect.Tick+=(_,_)=>{
            var review=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text=="Granska dubletter");
            if(review==null)return;
            inspect.Stop();var columns=Find<ListView>(review)!.Columns;
            restored=columns["Kommentar"]!.Width==0 && columns["Titel"]!.Width==193;
            review.Close();
        };
        inspect.Start();typeof(Desk).GetMethod("ReviewDuplicateGroup",flags)!.Invoke(reopened,[view,1L]);
        Check(restored,"Sparade dublettkolumner återställda i nytt fönster");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent,nint after,string cls,string title);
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
        var shell=typeof(Desk).Assembly.GetType("MyLibrary.App.ShellFile")!;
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
    static T? FindNamed<T>(Control c,string text) where T:Control {if(c is T match && c.Text==text)return match;foreach(Control child in c.Controls)if(FindNamed<T>(child,text) is {} found)return found;return null;}
    static T? Find<T>(Control c) where T : Control { if (c is T match) return match; foreach (Control child in c.Controls) if (Find<T>(child) is { } found) return found; return null; }
}




