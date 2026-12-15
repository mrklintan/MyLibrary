using System.Data;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.TagFileNames;
using SW = System.Windows;

internal partial class Checks
{
    static string Hash(string path)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    static TagFilePlan PlanOne(string template,string path,Dictionary<string,string?> tags,int count=1,string? playlist=null)=>
        TagToFile.Plan(FileNameTemplate.Parse(template),[new TagFileSource(path,1,tags)],count,playlist,(_,_)=>false)[0];

    static void CheckTagFileNames(string temp,string sample)
    {
        // Engine: template, naming rules and folders.
        const string stored="%spellista%\\%nr% - 100%% %artist%";
        Check(FileNameTemplate.Parse(stored).Format()==stored && FileNameTemplate.Parse(stored).Parts.Count(p=>p.Kind==PartKind.Folder)==1,
            "Mallen läses och skrivs tillbaka med fri text, % och mappavskiljare");
        foreach(var broken in new[]{"%okänt%","%artist"})
            try{FileNameTemplate.Parse(broken);throw new Exception("Trasig mall accepterades: "+broken);}catch(FormatException){}
        Check(true,"Okänt fält och trasig platshållare ger mallfel");
        var tags=new Dictionary<string,string?>{["artist"]="Artist",["titel"]="Titel"};
        Check(PlanOne(FileNameTemplate.Default,@"C:\a\x.mp3",tags,19).RelativePath=="01 - Artist - Titel.mp3"
            && PlanOne(FileNameTemplate.Default,@"C:\a\x.mp3",tags,120).RelativePath=="001 - Artist - Titel.mp3","Nr fylls ut efter antal rader");
        var missing=PlanOne(FileNameTemplate.Default,@"C:\a\x.mp3",new(){["titel"]="Intro"},19);
        Check(missing.RelativePath=="01 - Intro.mp3" && missing.Notes.Any(n=>n.Contains("Artist")),"Saknad tagg lämnar inget hängande skiljetecken och ger en varning");
        var fallback=PlanOne("%artist%",@"C:\a\Original.aif",new());
        Check(fallback.RelativePath=="Original.aif" && fallback.Notes.Count>0,"Utan användbara delar används originalets namn med varning");
        Check(PlanOne("%artist% - %titel%",@"C:\a\x.mp3",new(){["artist"]="AC/DC",["titel"]="Live: \"1991\""}).RelativePath=="AC_DC - Live_ _1991_.mp3",
            "Otillåtna tecken i taggvärden ersätts med _");
        Check(PlanOne("%titel%",@"C:\a\x.mp3",new(){["titel"]="NUL"}).RelativePath=="_NUL.mp3","Reserverat enhetsnamn med filändelse får _ framför");
        var longName=PlanOne("%titel%",@"C:\a\x.mp3",new(){["titel"]=string.Concat(Enumerable.Repeat("å😀",200))});
        Check(longName.RelativePath!.Length<=255 && longName.RelativePath.EndsWith(".mp3") && !char.IsHighSurrogate(longName.RelativePath[^5])
            && longName.Notes.Count>0,"Långt Unicode-namn kortas utan att dela tecken och behåller filändelsen");
        var album=new Dictionary<string,string?>{["artist"]="A",["titel"]="T",["album"]="X/Y"};
        Check(PlanOne("%spellista%\\%nr% - %artist% - %titel%",@"C:\a\x.mp3",album,19,"Slut").RelativePath==@"Slut\01 - A - T.mp3"
            && PlanOne("%album%\\%nr% - %titel%",@"C:\a\x.mp3",album,19).RelativePath==@"X_Y\01 - T.mp3"
            && PlanOne("%artist%\\%album%\\%nr% - %titel%",@"C:\a\x.mp3",album,19).RelativePath==@"A\X_Y\01 - T.mp3",
            "Mallar med Spellista, Album och flera nivåer ger rätt relativa delar; snedstreck i taggar skapar inga nivåer");
        Check(PlanOne("%album%\\%titel%",@"C:\a\x.mp3",tags).Error?.Contains("Album saknas")==true
            && PlanOne("%album%\\%titel%",@"C:\a\x.mp3",new(){["album"]="..",["titel"]="T"}).Error!=null,"Tom eller .. mappdel ger radfel");
        Check(new[]{@"C:\%titel%",@"..\%titel%",@"\\server\%titel%",@"\%titel%",@"%titel%\"}.All(t=>FileNameTemplate.Parse(t).Error!=null),
            "Absoluta mallar, UNC och .. avvisas");

        // Rename mode: the existing file moves, the library follows and nothing is overwritten.
        string dir=Directory.CreateDirectory(Path.Combine(temp,"tagfile-rename")).FullName;
        string song=Path.Combine(dir,"Låt.mp3"),other=Path.Combine(dir,"Annan.mp3");
        File.Copy(sample,song);File.Copy(sample,other);
        var db=new Library(Path.Combine(temp,"tagfile.sqlite"));db.Init();db.AddRoot(dir);
        new Scanner(db).Run(dir,default);
        long list=db.SaveDjPlaylist("Lista",[song,other]);
        var renamer=new LibraryRenamer(db,dir);
        IReadOnlyList<TagFileResult> Rename(string path,string template,Dictionary<string,string?> values)=>TagToFile.Rename(
            TagToFile.Plan(FileNameTemplate.Parse(template),[new TagFileSource(path,1,values)],1,null,renamer.Occupied),renamer);
        string ListPaths()=>string.Join("|",db.Query(Library.BuildQuery("",true,[],collection:list)).Rows.Cast<DataRow>().Select(r=>(string)r["Sökväg"]).Order());
        string hash=Hash(song);
        var moved=Rename(song,"%album%\\%titel%",new(){["album"]="Album",["titel"]="Ny"})[0];
        string target=Path.Combine(dir,"Album","Ny.mp3");
        Check(moved.Error==null && moved.Target==target && !File.Exists(song) && Hash(target)==hash && Directory.GetFiles(dir,"*.mp3",SearchOption.AllDirectories).Length==2
            && ListPaths().Contains(target) && !ListPaths().Contains(song),"Namnbyte flyttar filen utan extra kopia och uppdaterar spellistan");
        Check(Rename(target,"%album%\\%titel%",new(){["album"]="Album",["titel"]="Ny"})[0].Target==target,"Oförändrat mål lämnar filen orörd");
        string upper=Path.Combine(dir,"Album","NY.mp3");
        Check(Rename(target,"%album%\\%titel%",new(){["album"]="Album",["titel"]="NY"})[0].Target==upper
            && Directory.GetFiles(Path.Combine(dir,"Album")).Single()==upper && ListPaths().Contains(upper),"Ändring enbart av bokstavsstorlek byter namn");
        string otherHash=Hash(other);
        var suffixed=Rename(upper,"%titel%",new(){["titel"]="Annan"})[0];
        Check(suffixed.Target==Path.Combine(dir,"Annan (2).mp3") && Hash(other)==otherHash,"Namnbyte skriver aldrig över en annan fil");
        string locked=suffixed.Target!;
        TagFileResult failed;
        using(new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None))failed=Rename(locked,"%titel%",new(){["titel"]="Låst"})[0];
        Check(failed.Target==null && failed.Error!=null && File.Exists(locked) && !File.Exists(Path.Combine(dir,"Låst.mp3")) && ListPaths().Contains(locked),
            "Misslyckat namnbyte rapporteras och lämnar fil och bibliotek oförändrade");
        File.WriteAllText(Path.Combine(dir,"Hinder"),"");
        var stopped=Rename(locked,"%album%\\%titel%",new(){["album"]="Hinder",["titel"]="X"})[0];
        Check(stopped.Error?.Contains("blockerar")==true && File.Exists(locked) && ListPaths().Contains(locked),"Namnbyte stoppas av en fil som blockerar undermappen");
        using(var c=db.Open())Library.Exec(c,"CREATE TRIGGER fail_rename BEFORE UPDATE OF path ON songs WHEN NEW.path LIKE '%Databasfel%' BEGIN SELECT RAISE(ABORT,'låst rad'); END");
        var both=TagToFile.Rename(TagToFile.Plan(FileNameTemplate.Parse("%titel%"),
            [new TagFileSource(locked,1,new Dictionary<string,string?>{["titel"]="Databasfel"}),new TagFileSource(other,2,new Dictionary<string,string?>{["titel"]="Efter"})],2,null,renamer.Occupied),renamer);
        using(var c=db.Open())Library.Exec(c,"DROP TRIGGER fail_rename");
        Check(both[0].Error?.Contains("låst rad")==true && File.Exists(locked) && ListPaths().Contains(locked)
            && both[1].Target==Path.Combine(dir,"Efter.mp3") && File.Exists(both[1].Target) && ListPaths().Contains(both[1].Target!),
            "Databasfel vid ett namnbyte rapporteras per fil och nästa fil döps ändå om");

        // Export: copies in playlist order; originals, taggar och databas lämnas orörda.
        string source=Directory.CreateDirectory(Path.Combine(temp,"tagfile-export")).FullName;
        string a=Path.Combine(source,"a.mp3"),b=Path.Combine(source,"b.mp3"),dead=Path.Combine(source,"c.mp3");
        foreach(var (path,artist,title,albumName) in new[]{(a,"A","T1","Z"),(b,"B","T2","X/Y"),(dead,"C","T3","Z")}){
            File.Copy(sample,path);
            using var audio=TagLib.File.Create(path);
            audio.Tag.Performers=[artist];audio.Tag.Title=title;audio.Tag.Album=albumName;audio.Save();
        }
        db.AddRoot(source);new Scanner(db).Run(source,default);
        long playlist=db.SaveDjPlaylist("Slut",[b,a,dead]);
        File.Delete(dead);new Scanner(db).Run(source,default);
        var exporter=new LibraryExport(db);
        var (rows,isPlaylist)=exporter.Rows(playlist,false);
        Check(isPlaylist && rows.Rows.Count==3,"Spellistans rader hämtas i ordning med död länk");
        var hashes=new[]{a,b}.ToDictionary(p=>p,Hash);
        string Base(string name)=>Directory.CreateDirectory(Path.Combine(temp,"tagfile-"+name)).FullName;

        string plain=Base("plain");
        var result=exporter.Run(playlist,false,ExportFormat.Copy,plain);
        Check(result.Exported==2 && result.Skipped==1 && Directory.GetFiles(plain).Select(Path.GetFileName).Order().SequenceEqual(["a.mp3","b.mp3"]),
            "Utan Döp om filer kopieras originalnamnen");

        string named=Base("named");
        var template=FileNameTemplate.Parse("%spellista%\\%nr% - %artist% - %titel%");
        var plans=TagFileTargets.PlanCopy(rows,"Slut",template,named);
        Check(plans.Select(p=>p.RelativePath).SequenceEqual([@"Slut\1 - B - T2.mp3",@"Slut\2 - A - T1.mp3",null]) && plans[2].Error=="Död länk"
            && !Directory.Exists(Path.Combine(named,"Slut")),"Förhandsvisningen följer spellistans ordning och skapar inga mappar");
        result=exporter.CopyNamed(rows,"Slut",template,named);
        Check(result.Exported==2 && result.Skipped==1 && result.FirstIssue!.Contains("Död länk")
            && File.Exists(Path.Combine(named,@"Slut\1 - B - T2.mp3")) && File.Exists(Path.Combine(named,@"Slut\2 - A - T1.mp3")),
            "Döp om filer kopierar med mallens namn i undermappen och hoppar över död länk");
        result=exporter.CopyNamed(rows,"Slut",template,named);
        Check(result.Exported==2 && File.Exists(Path.Combine(named,@"Slut\1 - B - T2 (2).mp3"))
            && TagFileTargets.PlanCopy(rows,"Slut",template,named)[0].RelativePath==@"Slut\1 - B - T2 (3).mp3","Befintlig fil ger suffix i både plan och kopia");

        string same=Base("same");
        var collide=FileNameTemplate.Parse("%spellista%");
        result=exporter.CopyNamed(rows,"Slut",collide,same);
        Check(Directory.GetFiles(same).Select(Path.GetFileName).Order().SequenceEqual(["Slut (2).mp3","Slut.mp3"]),"Krock inom exporten får suffix");
        var longRows=rows.Copy();longRows.Rows[0]["Titel"]=new string('x',300);longRows.Rows[1]["Titel"]=new string('x',300);
        result=exporter.CopyNamed(longRows,null,FileNameTemplate.Parse("%titel%"),Base("long"));
        Check(result.Exported==2 && Directory.GetFiles(Path.Combine(temp,"tagfile-long")).All(f=>Path.GetFileName(f).Length<=255 && f.EndsWith(".mp3")),
            "Suffix vid krock håller längdtaket");

        string folders=Base("folders");
        result=exporter.CopyNamed(rows,null,FileNameTemplate.Parse("%album%\\x"),folders);
        Check(File.Exists(Path.Combine(folders,"Z","x.mp3")) && File.Exists(Path.Combine(folders,"X_Y","x.mp3")),"Samma filnamn i olika undermappar är ingen krock");
        string blocked=Base("blocked");
        File.WriteAllText(Path.Combine(blocked,"Z"),"");
        Check(TagFileTargets.PlanCopy(rows,null,FileNameTemplate.Parse("%album%\\%titel%"),blocked).Count(plan=>plan.Error?.Contains("blockerar")==true)==1 && !Directory.Exists(Path.Combine(blocked,"X_Y")),
            "Förhandsvisningen visar att en fil blockerar undermappen, utan att skapa mappar");
        result=exporter.CopyNamed(rows,null,FileNameTemplate.Parse("%album%\\%titel%"),blocked);
        Check(result.Exported==1 && result.FirstIssue!.Contains("blockerar") && File.Exists(Path.Combine(blocked,"X_Y","T2.mp3")),"En fil som blockerar en undermapp ger radfel");
        try{exporter.CopyFile(a,blocked,@"..\ute.mp3");throw new Exception("Kopia utanför basmappen accepterades");}
        catch(IOException){Check(!File.Exists(Path.Combine(temp,"ute.mp3")),"Ingen kopia hamnar utanför vald basmapp");}
        string junction=Path.Combine(blocked,"Länk");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",$"/c mklink /J \"{junction}\" \"{temp}\""){CreateNoWindow=true,UseShellExecute=false})!.WaitForExit();
        if(Directory.Exists(junction)){
            try{exporter.CopyFile(a,blocked,@"Länk\ute.mp3");throw new Exception("Kopia via länk accepterades");}
            catch(IOException){Check(!File.Exists(Path.Combine(temp,"ute.mp3")),"En länk i målvägen leder inte kopian utanför basmappen");}
            finally{Directory.Delete(junction);}
        }
        try{exporter.CopyNamed(rows,null,template,Path.Combine(temp,"saknas"));throw new Exception("Saknad målmapp accepterades");}
        catch(DirectoryNotFoundException){Check(true,"Saknad målmapp ger exportfel");}
        Check(hashes.All(pair=>File.Exists(pair.Key) && Hash(pair.Key)==pair.Value),"Originalen har kvar namn och innehåll");

        // Window: Döp om filer is off at every open, also with a saved template, and only then the template applies.
        string settings=Path.Combine(temp,"tagfile-settings.json");
        new Settings{CopyTemplate="%album%\\%titel%"}.Save(settings);
        using var host=new WorkspaceHost(db,settings);
        string window=Base("window");
        var dialog=OnWpfDialog("Kopiera till mapp",dialog=>{
            var rename=WpfControl<SW.Controls.CheckBox>(dialog,"Döp om filer");
            var editor=WpfControl<SW.FrameworkElement>(dialog,"Filnamn och undermappar");
            var grid=WpfControl<SW.Controls.DataGrid>(dialog,"Förhandsvisning av nya namn");
            var copy=WpfControl<SW.Controls.Primitives.ButtonBase>(dialog,"Kopiera");
            string[] Targets()=>((IEnumerable<object>)grid.ItemsSource!).Select(row=>(string)row.GetType().GetProperty("Target")!.GetValue(row)!).ToArray();
            Check(rename.IsChecked==false && !editor.IsEnabled && !copy.IsEnabled && Targets().Take(2).SequenceEqual(["b.mp3","a.mp3"]),
                "Döp om filer är av när fönstret öppnas trots sparad mall, och förhandsvisningen visar originalnamnen");
            bool Shown(string text)=>Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text==text && t.Visibility==SW.Visibility.Visible);
            Check(Shown("Välj en målmapp."),"Saknad målmapp förklaras");
            WpfControl<SW.Controls.TextBox>(dialog,"Målmapp").Text=Path.Combine(window,"saknas");
            Check(!copy.IsEnabled && Shown("Mappen finns inte."),"En målmapp som inte finns förklaras");
            WpfControl<SW.Controls.TextBox>(dialog,"Målmapp").Text=window;
            Check(copy.IsEnabled,"Utan Döp om filer räcker en giltig målmapp");
            rename.IsChecked=true;
            Check(editor.IsEnabled && Targets().SequenceEqual([@"X_Y\T2.mp3",@"Z\T1.mp3","–"]) && WpfControl<SW.FrameworkElement>(dialog,"Fält Album")!=null,
                "Markering aktiverar redigeraren med sparad mall och visar förhandsvisningen");
            var add=WpfControl<SW.Controls.Primitives.ButtonBase>(dialog,"Lägg till fält");
            add.ContextMenu.Items.OfType<SW.Controls.MenuItem>().Single(item=>(string)item.Header=="Artist").RaiseEvent(new SW.RoutedEventArgs(SW.Controls.MenuItem.ClickEvent));
            Check(WpfControl<SW.FrameworkElement>(dialog,"Fält Artist")!=null,"Lägg till fält infogar ett chip");
            WpfControl<SW.Controls.TextBox>(dialog,"Text efter Artist").Text=":";
            // Moving a chip keeps the same chip, its neighbours' text and every other field.
            var template=(MyLibrary.Shell.Dialogs.TemplateEditor)editor;
            var artist=WpfControl<SW.FrameworkElement>(dialog,"Fält Artist");
            template.Swap(artist,-1);
            Check(template.Template.Format()=="%album%\\%artist%%titel%:" && WpfControl<SW.FrameworkElement>(dialog,"Fält Artist")==artist,
                "Ctrl+Vänster byter plats med föregående fält och behåller texten");
            template.Move(artist,WpfControl<SW.Controls.TextBox>(dialog,"Text i början"),0);
            Check(template.Template.Format()=="%artist%%album%\\%titel%:" && Logical(dialog).OfType<SW.DependencyObject>().Count(e=>SW.Automation.AutomationProperties.            GetName(e)=="Fält Artist")==1,
                            "Ett draget fält flyttas, inte kopieras");
            template.Move(artist,WpfControl<SW.Controls.TextBox>(dialog,"Text efter Titel"),1);
            Check(template.Template.Format()=="%album%\\%titel%:%artist%","Ett fält kan släppas mitt i en text");
            Check(!copy.IsEnabled && Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text.Contains("inte är tillåtna")),"Ogiltig mall blockerar Kopiera med felmeddelande");
            rename.IsChecked=false;
            Check(copy.IsEnabled && Targets().Take(2).SequenceEqual(["b.mp3","a.mp3"]),"Avmarkering tar bort mallkravet");
            WpfClick(dialog,"Kopiera");
        });
        var summary=Answer("Export",7);
        Invoke(host.Workspace,"CopyToFolder",playlist,"Slut",false);
        dialog();
        Check(summary.GetAwaiter().GetResult()=="Export","Sammanfattningen visas och erbjuder loggen när en fil hoppades över");
        Check(Directory.GetFiles(window).Select(Path.GetFileName).Order().SequenceEqual(["a.mp3","b.mp3"])
            && Field<Settings>(host.Workspace,"state").CopyTemplate=="%album%\\%titel%","Kopiering utan Döp om filer behåller originalnamnen och sparad mall");
    }

    static FileTagPlan ReadOne(string template,string path,Dictionary<string,string?>? tags=null)=>
        FileToTag.Plan(FileNameTemplate.Parse(template),[new TagFileSource(path,1,tags??new())],Library.NormalizeTag)[0];

    static string? Read(FileTagPlan plan,string id)=>plan.Fields.SingleOrDefault(field=>field.Id==id)?.Value;

    // Läs taggar från filnamn and Döp om filer från taggar on the list's selection, each run one undo step.
    static void CheckTagFileRuns(string temp,string sample)
    {
        var read=ReadOne("%artist% - %titel%",@"C:\m\AC_DC - Thunderstruck.mp3");
        Check(read.Error==null && Read(read,"artist")=="AC_DC" && Read(read,"titel")=="Thunderstruck","Fälten läses ur filnamnet utan filändelse");
        Check(ReadOne("%artist% - %titel%",@"C:\m\AC - DC - Thunderstruck.mp3").Error==FileToTag.Ambiguous,"Flera möjliga delningar ger Tvetydig");
        Check(ReadOne("%artist% - %titel%",@"C:\m\Bara titel.mp3").Error==FileToTag.NoMatch
            && ReadOne("%artist%\\%album%\\%titel%",@"C:\Skiva\Låt.mp3").Error==FileToTag.NoMatch,"Saknad fri text eller för få mappnivåer följer inte mallen");
        Check(Read(ReadOne("%artist% FEAT %titel%",@"C:\m\A feat B.mp3"),"titel")=="B","Fri text jämförs utan hänsyn till skiftläge");
        read=ReadOne("%album%\\%spårnummer% - %titel%",@"C:\m\Skiva\04 - Låt.mp3");
        Check(Read(read,"album")=="Skiva" && Read(read,"spårnummer")=="4","Mappnivån läses och inledande nollor normaliseras");
        read=ReadOne("%artist% - %titel%",@"C:\m\ - Titel.mp3",new(){["artist"]="Kvar"});
        Check(Read(read,"artist")==null && read.Fields.Single(f=>f.Id=="artist").Note!.Contains("Artist saknas") && read.Changes,"Tomt fält lämnas orört och övriga fält skrivs");
        read=ReadOne("%år% - %titel%",@"C:\m\x - T.mp3");
        Check(Read(read,"år")==null && read.Fields.Single(f=>f.Id=="år").Note!=null && Read(read,"titel")=="T","Ogiltigt värde skrivs inte och orsaken visas");
        read=ReadOne("%ignorera% - %titel%",@"C:\m\Skräp - T.mp3",new(){["titel"]="T"});
        Check(read.Fields.Single().Id=="titel" && !read.Changes,"Ignorera hoppar över en del och samma värde ändrar inget");
        Check(new[]{"%artist%%titel%","%nr% - %titel%","%titel% - %titel%","%ignorera%","%artist%\\\\%titel%"}.All(t=>FileNameTemplate.Parse(t).MatchError!=null)
            && FileNameTemplate.Parse("%ignorera% - %titel%").Error!=null,"Mallfel vid fält i följd, icke-taggar, dubbla fält, tom del och Ignorera i Döp om");

        string dir=Directory.CreateDirectory(Path.Combine(temp,"tagfile-runs")).FullName;
        var files=Enumerable.Range(1,100).Select(i=>Path.Combine(dir,$"{i:000} - Namn {i} - Rubrik {i}.mp3")).ToArray();
        for(int i=0;i<files.Length;i++){
            File.Copy(sample,files[i]);
            using var audio=TagLib.File.Create(files[i]);
            audio.Tag.Performers=[$"Artist {i+1}"];audio.Tag.Title=$"Titel {i+1}";audio.Tag.Album="Skiva";audio.Tag.Track=0;audio.Save();
        }
        var db=new Library(Path.Combine(temp,"tagfile-runs.sqlite"));db.Init();db.AddRoot(dir);
        new Scanner(db).Run(dir,default);
        string settings=Path.Combine(temp,"tagfile-runs.json");
        new Settings{Folder=dir,RenameTemplate="%album%\\%nr% - %artist% - %titel%",ImportTemplate="%spårnummer% - %artist% - %titel%"}.Save(settings);
        using var host=new WorkspaceHost(db,settings);
        var ws=host.Workspace;var list=ws.List;var grid=list.List;
        void PumpUntil(Func<bool> ready,string what){
            var deadline=Environment.TickCount64+20000;
            while(!ready() && Environment.TickCount64<deadline){PumpDispatcher();Thread.Sleep(12);}
            Check(ready(),what);
        }
        void Settle()=>PumpUntil(()=>!ws.Scan.Running && !Field<SW.Threading.DispatcherTimer>(ws,"refresh").IsEnabled && Field<HashSet<string>>(ws,"pendingPaths").Count==0,"Listan är i vila");
        string[] Shown()=>list.Rows.Select(row=>(string)row["Sökväg"]).Order().ToArray();
        PumpUntil(()=>grid.Items.Count==100,"Hundra filer visas");
        Settle();
        int changes=0;
        ws.CommandsChanged+=()=>changes++;
        grid.UnselectAll();
        Check(!ws.CanChangeFiles,"Utan markering är Taggar och filnamn inaktiva");
        grid.SelectAll();
        Check(ws.CanChangeFiles && changes>0,"Markering aktiverar kommandona och meddelar menyfliken");

        Invoke(ws,"AddFileItems",list.Rows.First(),"Titel");
        var menu=Field<SW.Controls.ContextMenu>(ws,"listMenu").Items.OfType<SW.Controls.MenuItem>().Single(item=>(string)item.Header=="Taggar och filnamn");
        var sub=menu.Items.OfType<SW.Controls.MenuItem>().ToList();
        Check(sub.Select(item=>(string)item.Header).SequenceEqual(["Döp om filer från taggar…","Läs taggar från filnamn…"]) && sub.All(item=>item.Command.CanExecute(null)),
            "Listans meny har undermenyn Taggar och filnamn med båda kommandona");

        string skiva=Path.Combine(dir,"Skiva");
        // Nr follows the visible order, so the expected names come from the rows as the list shows them.
        var renamed=list.Rows.Select((row,i)=>Path.Combine(skiva,$"{i+1:000} - {row["Artist"]} - {row["Titel"]}.mp3")).ToArray();
        var dialog=OnWpfDialog("Döp om filer från taggar",window=>{
            var preview=WpfControl<SW.Controls.DataGrid>(window,"Förhandsvisning av nya namn");
            PumpUntil(()=>preview.Items.Count==100,"Förhandsvisningen har en rad per fil");
            Check(preview.Items[0]!.GetType().GetProperty("Target")!.GetValue(preview.Items[0]) as string==Path.GetRelativePath(dir,renamed[0]),"Förhandsvisningen visar nytt namn under filens mapp i listans ordning");
            WpfClick(window,"Döp om");
        });
        var clock=System.Diagnostics.Stopwatch.StartNew();
        sub[0].Command.Execute(null);
        dialog();
        Console.WriteLine($"Döp om 100 filer: {clock.ElapsedMilliseconds} ms");
        Settle();
        PumpUntil(()=>Shown().SequenceEqual(renamed.Order()),"Omdöpta rader visas med nya sökvägar");
        Check(renamed.All(File.Exists) && !files.Any(File.Exists) && list.SelectedRows.Length==100 && ws.Status=="Döpte om 100 filer. Ctrl+Z ångrar.",
            "Döp om filer från taggar byter namn på alla, skapar undermappen och behåller markeringen");
        ws.Undo();
        Settle();
        PumpUntil(()=>Shown().SequenceEqual(files.Order()),"Ångrade rader visas med gamla sökvägar");
        Check(files.All(File.Exists) && !Directory.Exists(skiva),"Ångra återställer alla namn och tar bort undermappen som körningen skapade");

        // The audio between the tags and the untouched Album must survive both the run and its undo.
        string Audio(string path){long start,end;string album;using(var tags=TagLib.File.Create(path)){start=tags.InvariantStartPosition;end=tags.InvariantEndPosition;album=tags.Tag.Album;}using var stream=File.OpenRead(path);stream.Position=start;var bytes=new byte[end-start];stream.ReadExactly(bytes);return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))+album;}
        var audioBefore=files.Select(Audio).ToArray();
        grid.SelectAll();
        dialog=OnWpfDialog("Läs taggar från filnamn",window=>{
            var preview=WpfControl<SW.Controls.DataGrid>(window,"Förhandsvisning av taggar");
            PumpUntil(()=>preview.Items.Count==100,"Förhandsvisningen har en rad per fil");
            var first=(System.Data.DataRowView)preview.Items[0]!;
            Check(preview.Columns.Select(c=>(string)c.Header).SequenceEqual(["Fil","Spårnummer","Artist","Titel","Anmärkning"])
                && (string)first["artist"]=="Artist 1 → Namn 1" && (string)first["spårnummer"]=="1","Förhandsvisningen visar en kolumn per fält och gammalt → nytt");
            var run=WpfControl<SW.Controls.Primitives.ButtonBase>(window,"Skriv taggar");
            var gap=WpfControl<SW.Controls.TextBox>(window,"Text efter Spårnummer");
            gap.Text="";
            Check(!run.IsEnabled && Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.Visibility==SW.Visibility.Visible && t.Text=="Skriv text mellan Spårnummer och Artist, så att filnamnet kan delas."),
                "Mallfel inaktiverar Skriv taggar och visas vid redigeraren");
            gap.Text=" - ";
            PumpUntil(()=>run.IsEnabled,"Rättad mall aktiverar Skriv taggar");
            WpfClick(window,"Skriv taggar");
        });
        clock.Restart();
        ws.Execute(MyLibrary.Shell.Workspace.WorkspaceCommand.ImportFromName);
        dialog();
        Console.WriteLine($"Läs taggar från filnamn, 100 filer × 3 fält: {clock.ElapsedMilliseconds} ms");
        Settle();
        (string Artist,string Title,uint Track) Tags(string path){using var audio=TagLib.File.Create(path);return (audio.Tag.FirstPerformer,audio.Tag.Title,audio.Tag.Track);}
        PumpUntil(()=>list.Rows.Single(row=>(string)row["Sökväg"]==files[0])["Artist"].Equals("Namn 1"),"Listan visar de inlästa värdena");
        Check(files.Select((path,i)=>Tags(path)==($"Namn {i+1}",$"Rubrik {i+1}",(uint)(i+1))).All(ok=>ok) && files.Select(Audio).SequenceEqual(audioBefore) && list.SelectedRows.Length==100 && ws.Status=="Skrev taggar från filnamn i 100 filer. Ctrl+Z ångrar.",
            "Läs taggar från filnamn skriver tre fält i alla filer och lämnar Album och ljudet orörda");
        ws.Undo();
        Settle();
        Check(files.Select((path,i)=>Tags(path)==($"Artist {i+1}",$"Titel {i+1}",0u)).All(ok=>ok) && files.Select(Audio).SequenceEqual(audioBefore),"Ångra skriver tillbaka de gamla taggarna i alla filer, övriga taggar och ljudet är oförändrade");
        ws.Redo();
        Settle();
        Check(files.Select((path,i)=>Tags(path)==($"Namn {i+1}",$"Rubrik {i+1}",(uint)(i+1))).All(ok=>ok),"Gör om skriver alla tre fälten igen");
    }
}
