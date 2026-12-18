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

    static void CheckTemplateLayouts(string temp,string sample)
    {
        var path=Path.Combine(temp,"201 - Toto - Africa.mp3");
        File.Copy(sample,path);
        var table=new DataTable();
        foreach(string name in new[]{"Sökväg","Läsfel","Artist","Titel","Disknummer","Spårnummer"})table.Columns.Add(name);
        var row=table.Rows.Add(path,"","","","2","1");
        var ui=MyLibrary.Shell.UiText.Current;
        try{
            foreach(string language in new[]{"en","es","sv"})
            foreach(bool dark in new[]{true,false}){
                ui.Apply(language);
                string Label(BatchKey key)=>MyLibrary.Shell.Dialogs.BatchEditWindow.Label(key);
                string grouping=language switch{"sv"=>"Gruppering","es"=>"Agrupación",_=>"Grouping"};
                Check(Label(new("TIT1","TIT1"))==grouping+" · TIT1" && Label(new("Key","GEOB"))=="Key · GEOB"
                    && Label(new("Energy","GEOB",1))=="Energy · GEOB (2)" && Label(new("","GEOB")).EndsWith(" · GEOB")
                    && Label(new("XBAT","XBAT"))=="XBAT" && Label(new("TPUB","TPUB")).EndsWith(" · TPUB"),
                    "ID3-namn, beskrivningar och okänd ram på "+language);
                var settings=new Settings();
                foreach(string mode in new[]{"ReadTagsFromFileNamesText","RenameFilesFromTagsText","CopyToFolderText"}){
                    bool read=mode=="ReadTagsFromFileNamesText",copy=mode=="CopyToFolderText";
                    var check=OnWpfDialog(ui[mode],window=>{
                        Templated(window,dark);
                        if(copy)WpfCheck(window,ui["RenameFiles"],true);
                        if(read){
                            WpfClick(window,ui["FromSimple"]);
                            var editor=WpfControl<SW.Controls.TextBox>(window,ui["RegexMode"]);
                            Check(editor.Text.Contains("disknummer") && editor.Focus(),"Regex kan redigeras med tangentbordet");
                            editor.Text=@"^(\d)(\d{2}) - (.+?) - (.+)$";
                            var regex=WpfControl<MyLibrary.Shell.Dialogs.RegexEditor>(window);
                            var boxes=Logical(regex).OfType<SW.Controls.ComboBox>().Skip(1).ToArray();
                            string[] ids=["disknummer","spårnummer","artist","titel"];
                            for(int i=0;i<ids.Length;i++)boxes[i].SelectedValue=ids[i];
                            PumpDispatcher();
                            Check(regex.Template.MatchError==null && regex.Template.Regex!.Fields["2"]=="spårnummer","Valfria regexgrupper");
                            var example=WpfControl<SW.Controls.TextBox>(window,ui["File"]);
                            foreach(var (start,length,id) in new[]{(0,1,"disknummer"),(1,2,"spårnummer"),(6,4,"artist"),(13,6,"titel")}){
                                example.Select(start,length);regex.Capture(id);
                            }
                            var plan=TagFileTargets.PlanImport([row],regex.Template).Single();
                            Check(plan.Changes && Read(plan,"disknummer")=="2" && Read(plan,"spårnummer")=="1"
                                && Read(plan,"artist")=="Toto" && Read(plan,"titel")=="Africa","Byggaren läser alla markerade delar av exempelnamnet");
                            Check(!plan.Fields.Single(f=>f.Id=="spårnummer").Changes,"01 och 1 ger ingen ändring");
                            var invalid=TagFileTargets.PlanImport([row],FileNameTemplate.Parse("%ignorera% - %artist% - %år%")).Single();
                            Check(!invalid.Changes && invalid.Error!=null,"Ingen delskrivning vid ogiltigt år");
                            if(language=="sv" && dark){
                                void ActionOnTemplate(string label,string? newName=null){
                                    string action=ui["TemplateList"]+" ▾";
                                    WpfClick(window,action);
                                    var menu=WpfControl<SW.Controls.Button>(window,action).ContextMenu;
                                    var item=menu.Items.OfType<SW.Controls.MenuItem>().Single(i=>Equals(i.Header,label));
                                    menu.IsOpen=false;
                                    Action? prompt=newName==null?null:OnWpfDialog(label,w=>{
                                        WpfControl<SW.Controls.TextBox>(w).Text=newName;
                                        WpfClick(w,ui["Save"]);
                                    });
                                    item.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.MenuItem.ClickEvent));
                                    prompt?.Invoke();
                                }
                                WpfCheck(window,ui["ReplaceUnderscores"],true);
                                string before=regex.Template.Format();
                                ActionOnTemplate(ui["TemplateNew"],"Exempel");
                                ActionOnTemplate(ui["TemplateRename"],"Skiva");
                                WpfCheck(window,ui["ReplaceUnderscores"],false);
                                editor.Text="(";
                                ActionOnTemplate("Skiva");
                                Check(WpfControl<SW.Controls.CheckBox>(window,ui["ReplaceUnderscores"]).IsChecked==true && regex.Template.Format()==before && !settings.NamedTemplates.ContainsKey("read:Exempel"),
                                    "Spara, döp om och läs tillbaka regex med gruppkopplingar");
                                var filter=WpfControl<SW.Controls.ComboBox>(window,ui["PreviewTags"]);
                                var preview=WpfControl<SW.Controls.DataGrid>(window,ui["PreviewTags"]);
                                PumpShell(()=>preview.Items.Count==1);
                                filter.SelectedIndex=3;
                                Check(preview.Items.Count==0,"Ingen träff filtrerar bort matchningar");
                                filter.SelectedIndex=1;
                                Check(preview.Items.Count==1,"Ändrade visar matchningen igen");
                            }
                        }
                        foreach(var (width,scale) in new[]{(680,1.0),(1080,1.5)}){
                            window.Width=width;window.Height=640;
                            ((SW.FrameworkElement)window.Content).LayoutTransform=new SW.Media.ScaleTransform(scale,scale);
                            window.UpdateLayout();PumpDispatcher();
                            var grid=WpfControl<SW.Controls.DataGrid>(window);
                            Check(grid.ActualHeight>=65 && grid.ActualWidth>300 &&
                                Logical(window).OfType<SW.Controls.Button>().Where(b=>b.IsVisible).All(b=>b.ActualWidth>0 && b.ActualWidth<=grid.ActualWidth+1),
                                $"{window.Title} {language} dark={dark} {width} {scale}: knappar och förhandsgranskning ryms");
                        }
                        window.Close();
                    });
                    if(copy)MyLibrary.Shell.Dialogs.CopyToFolderWindow.Run(0,dark,table,null,FileNameTemplate.Default,settings,()=>{});
                    else MyLibrary.Shell.Dialogs.TagFileNameWindow.Run(0,dark,[row],null,read?"%disknummer:#%%spårnummer:?#% - %artist% - %titel%":FileNameTemplate.Default,read,settings,()=>{});
                    check();
                }
                var batch=OnWpfDialog(ui["BatchTitle"],window=>{
                    Templated(window,dark);
                    PumpShell(()=>((MyLibrary.Shell.Dialogs.BatchEditWindow)window).LoadedFiles==1);
                    var field=WpfControl<SW.Controls.TextBox>(window,ui["Artist"]);
                    var container=Logical(window).OfType<SW.Controls.ScrollViewer>().First();
                    double disabled=field.Opacity;
                    container.IsEnabled=false;
                    Check(disabled<1 && container.Opacity<1 && field.Opacity==1,"Inaktiva underkontroller dimmas bara en gång");
                    container.IsEnabled=true;
                    Check(field.Opacity==disabled,"Underkontroll dimmas igen när föräldern aktiveras");
                    var action=WpfControl<SW.Controls.ComboBox>(window,ui["Artist"]+" · "+ui["BatchAction"]);
                    Check(!action.IsEnabled && action.Opacity is >0 and <1,$"Dimmad åtgärd {language} dark={dark}");
                    WpfCheck(window,ui["Artist"],true);
                    Check(action.IsEnabled && action.Opacity==1,$"Aktiv åtgärd {language} dark={dark}");
                    Check(field.SelectionLength==field.Text.Length && field.Text.Length>0,"Batch P11: gemensamt värde markeras");
                    foreach(var (width,height,scale) in new[]{(620,420,1d),(1080,720,1d),(990,680,1.5),(1240,880,2d)}){
                        window.Width=width;window.Height=height;
                        ((SW.FrameworkElement)window.Content).LayoutTransform=new SW.Media.ScaleTransform(scale,scale);
                        window.UpdateLayout();PumpDispatcher();
                        var scroll=Logical(window).OfType<SW.Controls.ScrollViewer>().First();
                        var controls=Logical(window).OfType<SW.Controls.Button>().Where(b=>b.IsVisible);
                        Check(scroll.ViewportHeight>48 && controls.Count()>=4 && controls.All(b=>{
                            var top=b.TranslatePoint(new SW.Point(),window);
                            return top.X>=0 && top.X+b.ActualWidth*scale<=window.ActualWidth+2 && top.Y+b.ActualHeight*scale<=window.ActualHeight+2;
                        }),$"Batch P11: {language} dark={dark} {width} {scale} rullning och knappar");
                    }
                    window.Close();
                });
                settings.Dark=dark;
                MyLibrary.Shell.Dialogs.BatchEditWindow.Run(0,settings,Path.Combine(temp,"batchlayout.json"),[path]);
                batch();
            }
        }finally{ui.Apply("sv");}
    }

    static void CheckTagFileNames(string temp,string sample)
    {
        CheckTemplateLayouts(temp,sample);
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
        var numbered=new Dictionary<string,string?>{["disknummer"]="2",["spårnummer"]="1"};
        Check(PlanOne("%disknummer%%spårnummer%",@"C:\a\x.mp3",numbered).RelativePath=="201.mp3"
            && PlanOne("%disknummer:2%-%spårnummer:3%",@"C:\a\x.mp3",numbered).RelativePath=="02-001.mp3","Nummerformat och angränsande fält");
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
            audio.Tag.Performers=[artist];audio.Tag.Title=title;audio.Tag.Album=albumName;audio.Tag.Track=path==a?120u:1u;audio.Tag.TrackCount=0;audio.Save();
        }
        db.AddRoot(source);new Scanner(db).Run(source,default);
        long playlist=db.SaveDjPlaylist("Slut",[b,a,dead]);
        File.Delete(dead);new Scanner(db).Run(source,default);
        var exporter=new LibraryExport(db);
        var (rows,isPlaylist)=exporter.Rows(playlist,false);
        Check(isPlaylist && rows.Rows.Count==3,"Spellistans rader hämtas i ordning med död länk");
        var hashes=new[]{a,b}.ToDictionary(p=>p,Hash);
        string Base(string name)=>Directory.CreateDirectory(Path.Combine(temp,"tagfile-"+name)).FullName;

        db.PrepareTrackWidths(rows,playlist);
        var trackTemplate=FileNameTemplate.Parse("%spårnummer% - %titel%");
        string trackDir=Base("numbers");
        Check(TagFileTargets.PlanRename([rows.Rows[0]],"Slut",trackTemplate)[0].RelativePath=="001 - T2.mp3",
            "En vald rad använder hela spellistans största spårnummer");
        exporter.CopyNamed(rows,"Slut",trackTemplate,trackDir);
        Check(File.Exists(Path.Combine(trackDir,"001 - T2.mp3")) && File.Exists(Path.Combine(trackDir,"120 - T1.mp3")),
            "Kopiorna får samma bredd som i förhandsvisningen");
        db.PrepareTrackWidths(rows,null);
        Check(TagFileTargets.PlanRename([rows.Rows[0]],null,trackTemplate)[0].RelativePath=="01 - T2.mp3",
            "Annat album påverkar inte bredden");
        foreach(var (total,width) in new[]{(99,"01"),(100,"001"),(12,"01")}){
            using(var c=db.Open())Library.Exec(c,"UPDATE songs SET track_count=$p0 WHERE path=$p1",total,b);
            db.PrepareTrackWidths(rows,playlist);
            Check(TagFileTargets.PlanRename([rows.Rows[0]],"Slut",trackTemplate)[0].RelativePath==width+" - T2.mp3"
                && TagFileTargets.PlanCopy(rows,"Slut",trackTemplate,Base("width"))[0].RelativePath==width+" - T2.mp3","Totalantal "+total+" styr båda namnmallarna");
        }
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
        foreach(string id in new[]{"spårnummer","disknummer"}){
            string[] names=["1","01","12","101","201","215"];
            foreach(var (pattern,expected) in new (string,string?[])[]{
                ("*#",["1","1","12","101","201","215"]),("?#",[null,"1","12",null,null,null]),
                ("1?#",[null,null,null,"1",null,null]),("2?#",[null,null,null,null,"1","15"]),
                ("??#",[null,null,null,"101","201","215"])})
                Check(names.Select(n=>Read(ReadOne($"%{id}:{pattern}% - %titel%",$@"C:\m\{n} - Låt.mp3"),id)).SequenceEqual(expected),id+" "+pattern);
        }
        var expression=new RegexTemplate(@"^(\d)(\d{2}) - (.+?) - (.+)$",new(){["1"]="disknummer",["2"]="spårnummer",["3"]="artist",["4"]="titel"});
        string namedSettings=Path.Combine(temp,"named-templates.json");
        var presets=new Settings{NamedTemplates=new(){["read:Test"]=new FileNameTemplate(expression).Format(),["write:Test"]="%disknummer:2%"}};
        presets.Save(namedSettings);
        var loaded=Settings.Load(namedSettings);
        Check(loaded.NamedTemplates["read:Test"]==presets.NamedTemplates["read:Test"] && loaded.NamedTemplates["write:Test"]=="%disknummer:2%","Mallarna överlever omstart");
        var regexRead=ReadOne(new FileNameTemplate(expression).Format(),@"C:\m\201 - Toto - Africa.mp3");
        Check(Read(regexRead,"disknummer")=="2" && Read(regexRead,"spårnummer")=="1" && Read(regexRead,"titel")=="Africa","Regex grupper med sparad koppling");
        var optional=new RegexTemplate(@"(?:(?<disc>[0-9])-)?(?<track>[0-9]+)",new(){["disc"]="disknummer",["track"]="spårnummer"});
        var same=ReadOne(new FileNameTemplate(optional).Format(),@"C:\m\01.mp3",new(){["disknummer"]="3",["spårnummer"]="1"});
        Check(!same.Changes && same.Fields.Count==1,"Valfri grupp och normaliserat nummer lämnas orörda");
        var slow=new RegexTemplate("^(a+)+$",new(){["1"]="titel"});
        Check(ReadOne(new FileNameTemplate(slow).Format(),new string('a',90)+"!.mp3").Error==RegexTemplate.Timeout,"Regex har en tidsgräns");
        var converted=RegexTemplate.From(FileNameTemplate.Parse(@"CD%disknummer:#%\%spårnummer:?#% - [%titel%]"));
        Check(Read(ReadOne(new FileNameTemplate(converted).Format(),@"C:\m\CD2\01 - [Låt].mp3"),"titel")=="Låt","Regex från enkel mappmall");
        Check((expression with{Pattern="("}).Error!=null && (expression with{Fields=new(){["1"]="titel",["2"]="titel"}}).Error!=null,"Ogiltig regex och dubbla mål");
        var split=ReadOne("%disknummer:#%%spårnummer:?#% - %titel%",@"C:\m\201 - Låt.mp3");
        Check(Read(split,"disknummer")=="2" && Read(split,"spårnummer")=="1","Angränsande disk och spår");
        Check(ReadOne("%disknummer:*#%%spårnummer:*#%",@"C:\m\123.mp3").Error==FileToTag.Ambiguous,"Tvetydig nummerdelning");
        const string example=@"C:\m\Alok_Alan_Fitzpatrick_-_Friday,_I_m_In_Luv_Extended_Mix_.mp3";
        var underscore=FileNameTemplate.Parse("%artist%_-_%titel%");
        foreach(var mode in new[]{underscore,new FileNameTemplate(RegexTemplate.From(underscore))}){
            Check(Read(ReadOne(mode.Format(),example),"artist")=="Alok_Alan_Fitzpatrick","Understreck bevaras som standard");
            mode.ReplaceUnderscores=true;
            var clean=ReadOne(mode.Format(),example);
            Check(Read(clean,"artist")=="Alok Alan Fitzpatrick" && Read(clean,"titel")=="Friday, I m In Luv Extended Mix","Understreck rensas först efter matchning");
            var existing=ReadOne(mode.Format(),example,new(){["artist"]="Alok & Alan Fitzpatrick",["titel"]="Friday, I'm In Luv (Extended Mix)"});
            Check(!existing.Changes && existing.Error==null,"Befintlig interpunktion bevaras när filnamnet förenklats");
            var blank=ReadOne(mode.Format(),@"C:\m\A__B_-___.mp3",new(){["titel"]="Behåll"});
            Check(Read(blank,"artist")=="A B" && !blank.Fields.Single(f=>f.Id=="titel").Changes,"Tom titel rensas inte");
        }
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
        var entries=Field<SW.Controls.ContextMenu>(ws,"listMenu").Items.OfType<SW.Controls.MenuItem>().ToList();
        var edit=entries.Single(i=>(string)i.Header=="Redigera…");
        Check(entries.All(i=>(string)i.Header!="Redigera") && entries[entries.IndexOf(edit)-1].Header.ToString()=="Kopiera" &&
            edit.InputGestureText=="Ctrl+Shift+E" && edit.Command.CanExecute(null),"Batch P07: menyplats och genväg");
        foreach(bool restore in new[]{false,true}){
            var inspect=OnWpfDialog("Redigera taggar",window=>{
                Templated(window);
                var editor=(MyLibrary.Shell.Dialogs.BatchEditWindow)window;
                PumpUntil(()=>editor.LoadedFiles==100,"Batch P07: alla markerade filer");
                if(restore)Check(window.WindowState==SW.WindowState.Maximized,"Batch P07: återställ maximering");
                window.WindowState=restore?SW.WindowState.Normal:SW.WindowState.Maximized;
                window.Close();
            });
            edit.Command.Execute(null);
            inspect();
        }
        var checkFields=OnWpfDialog("Redigera taggar",window=>{
            Templated(window);
            var editor=(MyLibrary.Shell.Dialogs.BatchEditWindow)window;
            PumpUntil(()=>editor.LoadedFiles==100,"Batch P08: fält inlästa");
            var artist=WpfControl<SW.Controls.TextBox>(window,"Artist");
            var actions=WpfControl<SW.Controls.ComboBox>(window,"Artist · Åtgärd");
            Check(!artist.IsEnabled && !actions.IsEnabled && artist.Text=="" &&
                Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.Text=="<olika värden>" && t.Visibility==SW.Visibility.Visible),
                "Batch P08: olika värden visas separat");
            WpfCheck(window,"Artist",true);
            Check(artist.IsEnabled && artist.IsKeyboardFocused && actions.Items.Count==4,"Batch P08: fokus och fyra åtgärder");
            artist.Text="Ny artist";
            actions.SelectedIndex=3;
            Check(!artist.IsEnabled && artist.Text=="" && WpfControl<SW.Controls.ComboBox>(window,"BPM · Åtgärd").Items.Count==2,
                "Batch P08: inaktivt vid rensning och två talåtgärder");
            actions.SelectedIndex=0;
            Check(artist.Text=="Ny artist","Batch P08: utkast bevaras vid byte av åtgärd");
            WpfCheck(window,"Artist",false);
            Check(!artist.IsEnabled && !actions.IsEnabled && actions.Opacity<1,"Batch P08: avmarkering dimmar åtgärden igen");
            var search=WpfControl<SW.Controls.TextBox>(window,"Sök tagg…");
            WpfCheck(window,"Energi",true);
            WpfControl<SW.Controls.TextBox>(window,"Energi").Text="11";
            var searchTime=System.Diagnostics.Stopwatch.StartNew();
            search.Text="Genre";
            window.UpdateLayout();
            Console.WriteLine($"Batch P11: sökning i 100-filsurval på {searchTime.Elapsed.TotalMilliseconds:F2} ms");
            Check(Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.Text.Contains("Dolda val 1")) &&
                !WpfControl<SW.Controls.Button>(window,"Skriv taggar").IsEnabled,"Batch P09: dolt ogiltigt val blockerar");
            var add=OnWpfDialog("Ny tagg",prompt=>{
                var name=WpfControl<SW.Controls.TextBox>(prompt,"Taggnamn");
                var value=WpfControl<SW.Controls.TextBox>(prompt,"Värde");
                WpfClick(prompt,"Lägg till");
                name.Text="EnergyLevel";value.Text="Val";
                WpfClick(prompt,"Lägg till");
                Check(prompt.IsVisible,"Batch P09: tomt och reserverat namn");
                name.Text="DJ Test";WpfClick(prompt,"Lägg till");
            });
            WpfClick(window,"+ Lägg till tagg");add();
            Check(search.Text=="" && WpfControl<SW.Controls.TextBox>(window,"DJ Test · TXXX").IsEnabled,
                "Batch P09: ny rad ikryssad");
            search.Text="BPM";
            WpfClick(window,"Återställ");
            Check(!Logical(window).OfType<SW.Controls.CheckBox>().Any(c=>c.IsChecked==true) &&
                !Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.IsVisible && t.Text.Contains("DJ Test")),"Batch P09: återställ även dolda val");
            window.Close();
        });
        var hashes=files.Select(Hash).ToArray();
        edit.Command.Execute(null);
        checkFields();
        Check(files.Select(Hash).SequenceEqual(hashes),"Batch P09: Avbryt lämnar filer oförändrade");
        var menu=Field<SW.Controls.ContextMenu>(ws,"listMenu").Items.OfType<SW.Controls.MenuItem>().Single(item=>(string)item.Header=="Taggar och filnamn");
        var sub=menu.Items.OfType<SW.Controls.MenuItem>().ToList();
        Check(sub.Select(item=>(string)item.Header).SequenceEqual(["Döp om filer från taggar…","Läs taggar från filnamn…"]) && sub.All(item=>item.Command.CanExecute(null)),
            "Listans meny har undermenyn Taggar och filnamn med båda kommandona");

        var writeTags=OnWpfDialog("Redigera taggar",window=>{
            Templated(window);
            PumpUntil(()=>((MyLibrary.Shell.Dialogs.BatchEditWindow)window).LoadedFiles==100,"Batch P10: 100 filer");
            Check(!WpfControl<SW.Controls.Button>(window,"Skriv taggar").IsEnabled,"Batch P10: inget att skriva");
            WpfCheck(window,"Genre",true);
            WpfControl<SW.Controls.TextBox>(window,"Genre").Text="House";
            WpfCheck(window,"LibraryNote · TXXX",true);
            WpfControl<SW.Controls.ComboBox>(window,"LibraryNote · TXXX · Åtgärd").SelectedIndex=2;
            WpfControl<SW.Controls.TextBox>(window,"LibraryNote · TXXX").Text=" Mix";
            WpfControl<SW.Controls.TextBox>(window,"Sök tagg…").Text="Genre";
            Check(Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.Text.Contains("Ändras 100") && t.Text.Contains("Dolda val 1")),
                "Batch P10: dolda val räknas");
            WpfClick(window,"Skriv taggar");
        });
        ws.Execute(MyLibrary.Shell.Workspace.WorkspaceCommand.BatchEdit);
        writeTags();Settle();
        PumpUntil(()=>list.Rows.All(row=>(string)row["Genre"]=="House"),"Batch P10: publicerat index");
        Check(list.SelectedRows.Length==100 && ws.History.Items(ws.History.Next(false)!.Id).Count==100 &&
            files.All(p=>BatchTags.ReadOne(p).Values[new("LibraryNote","TXXX")].Text=="behåll Mix") &&
            db.Query(Library.BuildQuery(dir,true,[],media:true)).Select("Genre='House'").Length==100,
            "Batch P10: urval, egen tagg, sökning och gemensamt steg");
        ws.Undo();Settle();
        Check(files.All(p=>BatchTags.ReadOne(p).Values[new("LibraryNote","TXXX")].Text=="behåll"),"Batch P10: Ångra");
        grid.SelectAll();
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
            Check(preview.Columns.Select(c=>(string)c.Header).SequenceEqual(["Fil","Spårnummer","Artist","Titel","Status"])
                && (string)first["Resultat"]=="Uppdateras" && (string)first["artist"]=="Artist 1 → Namn 1" && (string)first["spårnummer"]=="1","Förhandsvisningen visar en kolumn per fält och gammalt → nytt");
            var run=WpfControl<SW.Controls.Primitives.ButtonBase>(window,"Skriv taggar");
            var gap=WpfControl<SW.Controls.TextBox>(window,"Text efter Spårnummer");
            gap.Text="";
            Check(!run.IsEnabled && Logical(window).OfType<SW.Controls.TextBlock>().Any(t=>t.Visibility==SW.Visibility.Visible && t.Text=="Skriv text mellan Spårnummer och Artist, så att filnamnet kan delas."),
                "Mallfel inaktiverar Skriv taggar och visas vid redigeraren");
            gap.Text=" - ";
            PumpUntil(()=>run.IsEnabled,"Rättad mall aktiverar Skriv taggar");
            WpfClick(window,"Konvertera mall");
            PumpUntil(()=>run.IsEnabled && preview.Items.Count==100,"Regex från enkel mall kan användas direkt");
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
        var stamps=files.Select(File.GetLastWriteTimeUtc).ToArray();
        foreach(bool mixed in new[]{false,true}){
            dialog=OnWpfDialog("Läs taggar från filnamn",window=>{
                var preview=WpfControl<SW.Controls.DataGrid>(window,"Förhandsvisning av taggar");
                var run=WpfControl<SW.Controls.Primitives.ButtonBase>(window,"Skriv taggar");
                if(mixed)WpfControl<SW.Controls.TextBox>(window,"Reguljärt uttryck").Text=@"^(?<spårnummer>0*1) - (?<artist>.+?) - (?<titel>.+)$";
                PumpUntil(()=>run.IsEnabled && preview.Items.Count==100,"Skriv taggar är aktiv utan ändringar");
                var status=preview.Items.Cast<DataRowView>().Select(r=>(string)r["Resultat"]).ToArray();
                Check(status.Count(s=>s=="Taggarna stämmer")== (mixed?1:100)
                    && status.Count(s=>s=="Hoppas över – ingen träff")== (mixed?99:0),"Status för oförändrade och omatchade filer");
                WpfClick(window,"Skriv taggar");
            });
            ws.Execute(MyLibrary.Shell.Workspace.WorkspaceCommand.ImportFromName);
            dialog();
            Check(ws.Status=="Inga taggar ändrades." && stamps.SequenceEqual(files.Select(File.GetLastWriteTimeUtc)),"Ingen fil skrivs när taggarna stämmer");
        }
        ws.Undo();
        Settle();
        Check(files.Select((path,i)=>Tags(path)==($"Artist {i+1}",$"Titel {i+1}",0u)).All(ok=>ok) && files.Select(Audio).SequenceEqual(audioBefore),"Ångra skriver tillbaka de gamla taggarna i alla filer, övriga taggar och ljudet är oförändrade");
        ws.Redo();
        Settle();
        Check(files.Select((path,i)=>Tags(path)==($"Namn {i+1}",$"Rubrik {i+1}",(uint)(i+1))).All(ok=>ok),"Gör om skriver alla tre fälten igen");
    }
}
