using System.Data;
using MyLibrary.Search;
using MyLibrary.Data;
using MyLibrary.App;
using MyLibrary.Shell.Workspace;
using MyLibrary.Audio;
using MyLibrary.Shell.DjSet;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Player;
using SW = System.Windows;
using Ui = Wpf.Ui.Controls;

internal partial class Checks
{
    static void CheckDjSet(string temp,string mp3)
    {
        foreach(var (key,style,target) in new[]{("11A","Energy Boost","1A"),("12A","Ett steg upp","1A"),
            ("1A","Ett steg ned","12A"),("2A","Jaws Mix","9A"),("2A","Pay Attention Mix","11A"),
            ("08A","Relativ dur/moll","8B"),("8B","Diagonal","7A")})
            Check(MixStyle.All.Single(s=>s.Name==style).Targets(Camelot.Parse(key)!.Value).Contains(Camelot.Parse(target)!.Value),key+" · "+style+" → "+target);
        var db=new Library(Path.Combine(temp,"dj.sqlite"));db.Init();
        string outer=Path.Combine(temp,"DJ-fixtur"), inner=Path.Combine(outer,"DJ"), peak=Directory.CreateDirectory(Path.Combine(inner,"Peak")).FullName;
        string Track(string name)=>Path.Combine(name=="Relativ"?peak:inner,name+".mp3");
        using(var conn=db.Open()){
            Library.Exec(conn,"INSERT INTO roots(path) VALUES($p0),($p1)",outer,inner);
            void Song(string name,string key,string bpm,int energy,string genre)=>Library.Exec(conn,
                "INSERT INTO songs(path,dir,name,title,musical_key,bpm,energy,genre,duration) VALUES($p0,$p1,$p2,$p2,$p3,$p4,$p5,$p6,60)",
                Track(name),Path.GetDirectoryName(Track(name)),name,key,bpm,energy,genre);
            Song("Intro","8A","140",6,"House");Song("Relativ","8B","140",6,"House");
            Song("Perfekt","08A","145,6",7,"Tech / House");Song("Halvtid","08A","70",6,"House");
            Song("Annan","8A","140",3,"Pop");Song("Okänd","","140",6,"House");
        }
        var all=db.Query(Library.BuildQuery("",true,[],media:true));
        var first=all.AsEnumerable().Single(r=>Equals(r["Titel"],"Intro"));
        var matches=DjSetMatcher.Match(all,[first],4,false,MixStyle.All.Where(s=>s.Basic).ToHashSet(),[5,6,7],new(StringComparer.OrdinalIgnoreCase){"house"},out int skipped);
        Check(skipped==1 && matches.AsEnumerable().Select(r=>r["Titel"]).SequenceEqual(["Perfekt","Relativ"]),"DJ-filter kombineras, 4 % inkluderas, set och ogiltig key utesluts");
        var half=DjSetMatcher.Match(all,[first],2,true,[MixStyle.All[0]],[6],[],out _);
        Check(half.Rows.Count==1 && Equals(half.Rows[0]["BPM-skillnad"],0m),"Halvtid mäts mot baslåtens tempo");
        var missing=all.Copy();
        void Variant(string title,object key,object bpm,object energy){
            var row=missing.Rows.Add(first.ItemArray);row["Titel"]=title;row["Sökväg"]=Track(title);row["Key"]=key;row["BPM"]=bpm;row["Energi"]=energy;
        }
        Variant("UtanBpm",first["Key"],DBNull.Value,first["Energi"]);Variant("UtanEnergi",first["Key"],first["BPM"],DBNull.Value);
        Variant("UtanBåda",DBNull.Value,DBNull.Value,first["Energi"]);Variant("FelKey","3A",DBNull.Value,first["Energi"]);
        DataTable Missing(DjSetMissing include,out int excluded,DataRow? basis=null)=>DjSetMatcher.Match(missing,[basis??missing.AsEnumerable().Single(r=>Equals(r["Titel"],"Intro"))],
            4,false,MixStyle.All.Where(s=>s.Basic).ToHashSet(),[5,6,7],new(StringComparer.OrdinalIgnoreCase){"house"},out excluded,include);
        static string Order(DataTable table)=>string.Join(",",table.AsEnumerable().Select(r=>r["Titel"]));
        Check(Order(Missing(default,out int strict))=="Perfekt,Relativ" && strict==4,"Utan kryssrutor utesluts låtar utan key, BPM eller energi och bara de som klarar övriga filter räknas");
        var noBpm=Missing(new(Bpm:true),out int keyOnly);
        Check(Order(noBpm)=="Perfekt,UtanBpm,Relativ" && keyOnly==3 && noBpm.Rows[1]["BPM-skillnad"] is DBNull,
            "Utan BPM släpper bara igenom saknad BPM; känd fel key filtreras och skillnaden saknas");
        var both=Missing(new(Bpm:true,Key:true),out int none);
        Check(Order(both)=="Perfekt,UtanBpm,Relativ,Okänd,UtanBåda" && none==1 && both.Rows[3]["Mix-stil"] is DBNull && Equals(both.Rows[3]["BPM-skillnad"],0m),
            "En låt utan både key och BPM kräver båda kryssrutorna och sorteras sist");
        var noEnergy=Missing(new(Energy:true),out _);
        Check(Missing(new(true,true,true),out _).Rows.Count-strict==Missing(default,out _).Rows.Count,"Antalet uteslutna är exakt de träffar som rutorna lägger till med genrefilter");
        Check(Order(noEnergy)=="UtanEnergi,Perfekt,Relativ" && noEnergy.Rows[0]["Energiskillnad"] is DBNull,"Utan energi släpper igenom saknad energi utan energiskillnad");
        var withoutBase=missing.AsEnumerable().Single(r=>Equals(r["Titel"],"UtanBpm"));
        var tempoFree=Missing(new(Bpm:true),out _,withoutBase);
        Check(Missing(default,out _,withoutBase).Rows.Count==0 && Order(tempoFree).Contains("Halvtid") && Order(tempoFree).Contains("Intro")
            && tempoFree.AsEnumerable().All(r=>r["BPM-skillnad"] is DBNull),"Baslåt utan BPM söker utan BPM-jämförelse när kryssrutan är på");
        static void Click(SW.UIElement button){button.RaiseEvent(new SW.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));PumpDispatcher();}
        static string Titles(DjSetWindow window)=>string.Join(",",window.Hits.Rows.Select(r=>r["Titel"]));
        static DjSetWindow.SetRow[] SetRows(DjSetWindow window)=>window.SetList.Items.Cast<DjSetWindow.SetRow>().ToArray();
        var state=new Settings();
        var virtualId=db.NewCollection("Favoriter");
        db.CollectionFiles(virtualId,[Track("Intro")],true);
        var childId=db.NewCollection("Undermapp",virtualId);
        db.CollectionFiles(childId,[Track("Relativ")],true);
        // The same shape as the folder pane: roots with subfolders, a branch of a nested root and a virtual library with a folder.
        static FolderEntry Entry(string key,string name,string hint,params FolderEntry[] children)=>new(key,name,hint,false,children);
        FolderEntry[] tree=[Entry("","Alla Bibliotek","",
            Entry(outer,"DJ-fixtur",outer,Entry(LibraryScope.BranchKey(outer,inner),"DJ",inner,Entry(LibraryScope.BranchKey(outer,peak),"Peak",peak))),
            Entry(inner,"DJ",inner,Entry(peak,"Peak",peak)),
            Entry(LibraryScope.ViewKey(-virtualId),"Favoriter","Eget bibliotek",Entry(LibraryScope.ViewKey(-childId),"Undermapp","Virtuell mapp")))];
        var form=new DjSetWindow(db,Track("Intro"),tree,"",state,CreateAudio){ShowActivated=false};
        // The app merges the tree's style and template; this check runs without the application resources.
        form.SourceTree.Resources.MergedDictionaries.Add(new SW.ResourceDictionary {Source=new Uri("pack://application:,,,/MyLibrary;component/Shell/Themes/Folders.xaml")});
        form.Show();
        PumpShell(()=>form.Ready && form.Hits.Rows.Count()==2);
        Check(form.Selected.Key==inner,"Alla förväljer den mest specifika roten");
        Click(form.SourceButton);
        Check(form.Flyout.IsOpen,"Biblioteksvalet öppnas som utfällbar meny");
        var allNode=(FolderNode)form.SourceTree.Items[0];
        var parent=allNode.Children.Single(n=>n.Name=="Favoriter");
        Check(parent.Children.Count==1 && !parent.IsExpanded,"Virtuella underbibliotek ligger i en hopfälld gren");
        // The hidden test window does not lay out its popup, so the tree's containers are generated by hand.
        var flyout=form.Flyout.Child;flyout.Measure(new(600,600));flyout.Arrange(new(flyout.DesiredSize));
        parent.IsSelected=true;PumpDispatcher();
        WpfKey(form.SourceTree,SW.Input.Key.Enter);
        PumpShell(()=>form.Ready && form.Hits.Rows.Count()==1);
        Check(Titles(form)=="Relativ" && !form.Flyout.IsOpen,"Enter i biblioteksträdet väljer förälder med barnets låtar och stänger menyn");
        var peakNode=allNode.Children.Single(n=>n.Key==inner).Children.Single();
        Check(peakNode.Name=="Peak","Biblioteksträdet visar fysiska undermappar");
        form.Commit(peakNode);
        PumpShell(()=>form.Ready && form.Selected==peakNode);
        Check(Titles(form)=="Relativ" && form.SourceButton.ToolTip as string==peak,"En vald undermapp begränsar träffarna till mappen");
        form.Commit(allNode);
        PumpShell(()=>form.Ready && form.Hits.Rows.Count()==2);
        foreach(var button in new[]{form.MixesButton,form.EnergyButton,form.MixesButton}){
            var timer=System.Diagnostics.Stopwatch.StartNew();
            Click(button);
            Check(form.Flyout.IsOpen && form.Flyout.PlacementTarget==button && timer.ElapsedMilliseconds<2000,
                $"Filtermenyn {SW.Automation.AutomationProperties.GetName(button)} öppnas på {timer.ElapsedMilliseconds} ms");
            Click(button);
            Check(!form.Flyout.IsOpen,"Ett nytt klick på samma knapp stänger filtermenyn");
        }
        static string Text(Ui.Button button)=>((SW.Controls.TextBlock)button.Content).Text;
        void Include(Ui.Button button,string label){
            Click(button);
            var box=WpfVisuals<SW.Controls.CheckBox>(form.Flyout.Child).Single(b=>Equals(b.Content,label));
            box.IsChecked=!box.IsChecked;box.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            PumpShell(()=>form.Ready);Click(button);
        }
        string range=form.Range.Text;
        form.NoBpm.IsChecked=true;PumpShell(()=>form.Ready);
        Check(form.Range.Text==range && !form.Message.Contains("BPM"),"Utan BPM visas direkt i statusraden: "+form.Message);
        form.NoBpm.IsChecked=false;PumpShell(()=>form.Ready);
        Check(form.Message.Contains("utan key/BPM"),"Avslagen kryssruta återställer statusraden: "+form.Message);
        Include(form.MixesButton,"Ta med låtar utan key");
        Check(Text(form.MixesButton).Contains("+ utan key") && !form.Message.Contains("key") && Titles(form).Contains("Okänd"),
            "Ta med låtar utan key märker Mix-stil och släpper igenom låt utan key: "+form.Message);
        Include(form.EnergyButton,"Ta med låtar utan energi");
        Check(Text(form.EnergyButton).Contains("+ utan energi"),"Ta med låtar utan energi märker Energi-knappen");
        Include(form.MixesButton,"Ta med låtar utan key");
        Include(form.EnergyButton,"Ta med låtar utan energi");
        PumpShell(()=>form.Ready && form.Hits.Rows.Count()==2);
        Check(!Text(form.MixesButton).Contains("utan") && !Text(form.EnergyButton).Contains("utan"),"Avslagna kryssrutor tar bort märkningen");
        var genre=form.Genre;
        Check(genre.Items.Contains("Tech"),"Genreväljaren innehåller Tech: "+string.Join(", ",genre.Items.Cast<string>()));
        genre.IsDropDownOpen=true;genre.SelectedItem="Tech";genre.IsDropDownOpen=false;PumpDispatcher();
        Ui.Button? Chip(string name)=>form.Chips.Children.OfType<Ui.Button>().SingleOrDefault(b=>SW.Automation.AutomationProperties.GetName(b)=="Ta bort "+name);
        Check(Chip("Tech")!=null,"Genreval skapar chip direkt");
        genre.ApplyTemplate();
        var genreEditor=(SW.Controls.TextBox)genre.Template.FindName("PART_EditableTextBox",genre);
        genre.Focus();genreEditor.Text="o";PumpDispatcher();
        Check(genre.Items.Count==3 && genre.Items[0] is DjSetWindow.AllMatches {Count:2},"Skriven genretext erbjuder Lägg till alla träffar först: "+string.Join(", ",genre.Items.Cast<object>()));
        genre.SelectedIndex=0;WpfKey(genre,SW.Input.Key.Enter);PumpDispatcher();
        Check(Chip("House")!=null && Chip("Pop")!=null && Chip("Tech")!=null && form.Chips.Children.Count==3 && genre.Text=="",
            "Lägg till alla träffar lägger till filtrerade genrer, behåller valda och dubblerar inte");
        Click(Chip("Pop")!);
        Click(Chip("Tech")!);
        PumpShell(()=>form.Ready && Chip("Tech")==null);
        var hit=form.Hits.Rows.Single(r=>Equals(r["Titel"],"Perfekt"));
        form.Hits.SetCurrent(hit,"Titel",true);
        WpfKey(form.Hits.List,SW.Input.Key.Enter);
        PumpShell(()=>form.Ready);
        Check(SetRows(form) is [_,{Titel:"Perfekt"}],"Enter lägger till vald låt sist");
        Check(!form.Hits.Rows.Any(r=>Equals(r["Titel"],"Perfekt")),"Ny baslåt utesluts direkt");
        var other=new DjSetWindow(db,Track("Intro"),tree,LibraryScope.ViewKey(-virtualId),state,CreateAudio){ShowActivated=false};
        other.Show();
        PumpShell(()=>other.Ready && other.Hits.Rows.Count()==1);
        Check(Titles(other)=="Relativ","Virtuellt bibliotek styr träffarna");
        var outerForm=new DjSetWindow(db,Track("Intro"),tree,LibraryScope.BranchKey(outer,peak),state,CreateAudio);
        Check(outerForm.Selected.Key==outer,"Öppnad fysisk rot har förtur vid överlapp, även från en undermapp");
        outerForm.Player.Dispose();
        form.PlaylistName.Text="Kvällsset";
        long saved=0;form.PlaylistSaved+=id=>saved=id;
        Click(form.SaveButton);
        Check(saved>0 && db.PlaylistIds().Contains(saved),"Spara skapar en intern spellista");
        foreach(var title in new[]{"Intro","Perfekt","Relativ"})File.Copy(mp3,Track(title));
        string[] initial=[Track("Intro"),Track("Perfekt")];
        string[] order=[Track("Relativ"),Track("Perfekt"),Track("Intro")];
        db.SaveDjPlaylist("Kvällsset",order,saved,initial);
        bool conflict=false;
        try{db.SaveDjPlaylist("Kvällsset",initial,saved,initial);}catch(IOException){conflict=true;}
        Check(conflict,"Samtidig redigering skyddar det nyare setet");
        var config=Path.Combine(temp,"dj-settings.json");
        new Settings{BackgroundScan=false,Folder=$"view:{-saved}|",Sort="Titel"}.Save(config);
        using(var host=new WorkspaceHost(db,config)){
            var workspace=host.Workspace;
            var list=workspace.List;var mainGrid=list.List;
            PumpShell(()=>mainGrid.Items.Count==3);
            Check(SelectedEntry(workspace).Name.Contains("Kvällsset") && list.Rows.Select(r=>(string)r["Sökväg"]).SequenceEqual(order),
                "Biblioteket visar den sparade spellistan i setordning");
            var numbered=list.Column("#")!;
            mainGrid.UpdateLayout();
            var top=list.Rows.First();
            var number=WpfVisuals<SW.Controls.DataGridCell>(mainGrid).Single(c=>c.DataContext==top && c.Column==numbered);
            var shown=WpfVisuals<SW.Controls.TextBlock>(number).Single();
            Check(numbered.DisplayIndex==0 && shown.TextAlignment==SW.TextAlignment.Right &&
                Equals(top["#"],"0001") && shown.Text=="1","Huvudlistan visar 1 högerjusterat och sorterar på 0001");
            var filtered=db.Query(Library.InPlaylistOrder(Library.BuildQuery("",true,[],paths:[order[2]],collection:saved),saved,true));
            Check(Equals(filtered.Rows[0]["#"],"0003"),"Filtrering behåller spellistans ursprungliga nummer");
            var mainPlayer=workspace.Player;
            int playing=0,mainPauses=0;
            mainPlayer.Playing+=()=>playing++;mainPlayer.Paused+=()=>mainPauses++;
            list.SetCurrent(top,"Titel",true);
            WpfKey(mainGrid,SW.Input.Key.Space);WpfKey(mainGrid,SW.Input.Key.Space);
            Check(playing==1 && mainPauses==1 && mainPlayer.Track==order[0],"Mellanslag spelar och pausar markerad låt i huvudfönstret");
            WpfKey(mainGrid,SW.Input.Key.F2);
            PumpShell(()=>list.Editor!=null);
            WpfKey(list.Editor!,SW.Input.Key.Space);
            Check(playing==1 && mainPauses==1 && list.Editor!=null,"Mellanslag i cellredigeringen styr inte spelaren");
            WpfKey(list.Editor!,SW.Input.Key.Escape);PumpDispatcher();
            Invoke(workspace,"AddFileItems",list.Rows.Skip(1).First(),"Titel");
            var entries=mainGrid.ContextMenu.Items.OfType<SW.Controls.MenuItem>().ToArray();
            Check(Equals(entries[0].Header,"Lyssna") && Equals(entries[1].Header,"Öppna") &&
                Equals(entries[^1].Header,"Ta bort fillänk från denna mapp") && !workspace.ListCommands.DeleteCommand.CanExecute(null),
                "Spellistans meny avslutas med borttagning av länk och tillåter inte filradering");
            entries[0].Command.Execute(null);
            Check(mainPlayer.Track==order[1] && playing==2,"Lyssna spelar den högerklickade låten");
            mainPlayer.Stop();
            var menu=workspace.FolderMenu(workspace.SelectedFolder);
            Check(MenuItem(menu,"Exportera").Children is {Count:3},"Sparad spellista har ordinarie exportmeny");
            MenuItem(menu,"Redigera spellista").Run!();
            var editor=Field<IEnumerable<SW.Window>>(workspace,"shellWindows").OfType<DjSetWindow>().Single();
            PumpShell(()=>editor.IsVisible && editor.Ready);
            Check(SetRows(editor) is [{Titel:"Relativ"},_,_],"Redigera öppnar hela den sparade spellistan");
            editor.SortSet(System.ComponentModel.ListSortDirection.Descending);
            Check(SetRows(editor)[0].Number==3,"Setredigeraren kan sortera fallande på sparad position");
            Templated(editor);
            var remove=WpfVisuals<Ui.Button>(editor.SetList).Single(b=>b.DataContext is DjSetWindow.SetRow {Index:1});
            Click(remove);
            Check(SetRows(editor).Length==2 && SetRows(editor)[0].Number==2,"Ta bort-knappen tar bort raden och behåller fallande sortering");
            Click(editor.SaveButton);
            Check(db.PlaylistIds().Count==1,"Spara uppdaterar samma spellista");
            host.Close();
            Check(!editor.IsVisible,"Setredigeraren stängs med huvudfönstret");
        }
        var m3u=Path.Combine(temp,"kväll.m3u");
        new LibraryExport(new Library(Path.Combine(temp,"dj.sqlite"))).Run(saved,false,ExportFormat.M3u,m3u);
        Check(File.ReadAllLines(m3u).Skip(1).SequenceEqual([Track("Relativ"),Track("Intro")]),"M3U bevarar sparad ordning efter redigering och återöppning");
        var csv=Path.Combine(temp,"kväll.csv");
        new LibraryExport(db).Run(saved,false,ExportFormat.Csv,csv);
        var lines=File.ReadAllLines(csv);
        Check(lines[0].Contains("\"Titel\"") && lines[0].Contains("\"Sökväg\"") && lines[1].Contains(Track("Relativ")),
            "CSV behåller svenska kolumnnycklar och följer setordningen");

        Templated(form);Templated(other);
        var player=form.Player;var second=other.Player;
        WpfKey(other.Hits.List,SW.Input.Key.Space);
        Check(second.Track==Track("Relativ") && second.IsPlaying,"Mellanslag spelar den markerade träffen");
        foreach(var (code,pause) in new[]{("en","Pause"),("es","Pausar"),("sv","Pausa")}){
            MyLibrary.Shell.UiText.Current.Apply(code);
            second.RefreshLanguage();
            Check(second.IsPlaying && second.Track==Track("Relativ") && second.ToggleButton.ToolTip?.ToString()?.StartsWith(pause)==true,
                $"Spelaren behåller spåret och visar rätt pausknapp vid byte till {code}");
        }
        WpfKey(other.Hits.List,SW.Input.Key.Space);
        Check(!second.IsPlaying,"Mellanslag pausar den markerade träffen");
        other.SetList.SelectedIndex=0;
        WpfKey(other.SetList,SW.Input.Key.Space);
        Check(second.Track==Track("Intro") && second.IsPlaying,"Mellanslag spelar markerad låt i spellistan");
        WpfKey(other.SetList,SW.Input.Key.Space);
        second.SeekTo(.5);
        Check(Math.Abs(second.Position.TotalSeconds/second.Duration.TotalSeconds-.5)<.04,"Klick i vågformen söker till rätt position");
        second.SeekBy(-TimeSpan.FromHours(1));
        Check(second.Position==TimeSpan.Zero,"Spolning bakåt stannar vid låtens början");
        second.SeekTo(1);second.SeekBy(PreviewPlayer.SeekStep);
        Check(second.Position<=second.Duration && second.Position>second.Duration-TimeSpan.FromSeconds(1),"Spolning framåt stannar vid låtens slut");
        second.SeekTo(0);
        var before=second.Position;
        WpfKey(other.PlaylistName,SW.Input.Key.Right);
        Check(second.Position==before,"→ i en textruta flyttar markören och spolar inte");
        WpfKey(other.Genre,SW.Input.Key.Right);
        Check(second.Position==before,"→ i genrerutan spolar inte");
        Check(WpfKey(other.SetList,SW.Input.Key.Right) && second.Position>before,"→ i spellistan spolar framåt");
        var forward=second.Position;
        WpfKey(other.SetList,SW.Input.Key.Left);
        Check(second.Position<forward,"← spolar bakåt");
        var basisHits=Titles(form);
        WpfKey(form.Hits.List,SW.Input.Key.Space);
        var playingHit=player.Track;
        form.SetList.SelectedIndex=0;
        Check(player.IsPlaying && player.Track==playingHit,"Markering i spellistan avbryter inte en spelande träff");
        Click(player.ToggleButton);
        Check(player.Track==Track("Intro") && player.IsPlaying && Titles(form)==basisHits,"Ett Play byter direkt till markerad spellistelåt utan att byta baslåt");
        Click(player.ToggleButton);
        Check(!player.IsPlaying && player.Track==Track("Intro"),"Play pausar den markerade låten");
        form.SetList.SelectedIndex=-1;player.Stop();
        form.SetList.SelectedIndex=1;
        Check(!player.IsPlaying && player.Track==Track((string)SetRows(form)[1].Titel),"Markering i spellistan visar låten i en vilande spelare");
        form.SetList.SelectedIndex=0;
        player.LoadTrack(mp3);
        var peaks=WaveformCache.GetAsync(mp3,default).GetAwaiter().GetResult();
        Check(peaks.Length>0 && ReferenceEquals(peaks,WaveformCache.GetAsync(mp3,default).GetAwaiter().GetResult()),"BASS avkodar och cachar waveform");
        PumpShell(()=>player.PeakCount>0);
        Check(player.Placeholder.Visibility!=SW.Visibility.Visible,"Platshållaren döljs när en låt är laddad");
        bool played=false,paused=false;
        player.Playing+=()=>played=true;player.Paused+=()=>paused=true;
        player.StartAt(.30);player.Toggle();
        Check(played && paused && Math.Abs(player.Position.TotalSeconds/player.Duration.TotalSeconds-.30)<.1,"Förhandslyssning från 30 % och paus");
        player.Toggle();
        Click(player.StopButton);
        Check(player.Track==null && player.PeakCount==0 && !player.IsPlaying && !player.StopButton.IsEnabled && player.ToggleButton.IsEnabled &&
            player.ToggleButton.Icon is Ui.SymbolIcon {Symbol:Ui.SymbolRegular.Play24} && player.Placeholder.Visibility==SW.Visibility.Visible,
            "Stopp tar bort låten: vågformen töms, stopp inaktiveras, play kan starta markerad låt och Ingen låt vald visas");
        Check(second.Track!=null,"Varje fönster har en egen spelare");
        other.Close();form.Close();
        Check(second.Track==null,"Varje fönster stänger sin egen spelare");
    }

    // True when the second element starts below the first, null when they share a row.
    static bool? Below(SW.UIElement root,SW.FrameworkElement upper,SW.FrameworkElement lower)
    {
        double top=lower.TranslatePoint(new(),root).Y,bottom=upper.TranslatePoint(new(0,upper.ActualHeight),root).Y;
        return top>=bottom?true:lower.TranslatePoint(new(0,lower.ActualHeight),root).Y>upper.TranslatePoint(new(),root).Y?null:false;
    }

    // The player status column: hidden until the row's track is loaded, accent bars that move while it plays and stand still when paused.
    static void CheckPlayerStatus(SW.Controls.DataGrid grid,MyLibrary.Shell.Player.PreviewPlayer player,string song,SW.Media.Color? accent,string where,string capture)
    {
        MyLibrary.Shell.Player.PlayingIndicator[] Shown(){PumpShell(()=>true);grid.UpdateLayout();return Descendants<MyLibrary.Shell.Player.PlayingIndicator>(grid).Where(i=>i.Visibility==SW.Visibility.Visible).ToArray();}
        player.Stop();
        PumpShell(()=>true);
        Check(Descendants<MyLibrary.Shell.Player.PlayingIndicator>(grid).Any() && Shown().Length==0,$"{where}: ingen spelarstatus utan laddad låt");
        player.LoadTrack(song);
        var loaded=Shown();
        Check(loaded.Length==1 && !loaded[0].Animating && (((SW.Shapes.Rectangle)loaded[0].Children[0]).Fill as SW.Media.SolidColorBrush)?.Color==accent,$"{where}: laddad låt visar stilla staplar i accentfärg");
        CaptureDialog(SW.Window.GetWindow(grid),capture);
        player.StartAt(0);
        Check(Shown() is [{Animating:true}],$"{where}: staplarna rör sig när låten spelas");
        player.Toggle();
        Check(Shown() is [{Animating:false}],$"{where}: staplarna står still vid paus");
        player.Stop();
        Check(Shown().Length==0,$"{where}: spelarstatus försvinner efter Stopp");
    }

    // The DJ window and the shared player in the current theme: title bar, focus ring and hover stroke contrast, and captures.
    static void CheckDjWindow(SW.Window shell,LibraryWorkspace view,Library db,string song,bool dark)
    {
        string theme=dark?"dark":"light",named=dark?"mörkt":"ljust";
        var dj=new DjSetWindow(db,song,view.Folders,view.SelectedFolder,new Settings(),CreateAudio);
        Invoke(view,"ShowDjSet",dj);
        try
        {
            PumpShell(()=>dj.IsVisible && dj.Ready);
            static IEnumerable<FolderNode> Nodes(IEnumerable<FolderNode> nodes)=>nodes.SelectMany(node=>Nodes(node.Children).Prepend(node));
            var djKeys=Nodes((IEnumerable<FolderNode>)dj.SourceTree.ItemsSource).Select(node=>node.Key).ToArray();
            Check(djKeys.SequenceEqual(AllFolders(view.Folders).Select(entry=>entry.Key)) && djKeys.Length>3,
                "Biblioteksvalet i DJ set visar bibliotekspanelens träd med virtuella undermappar");
            CheckDarkTitle(dj,dark,"Skapa DJ set");
            var player=dj.Player;
            player.LoadTrack(song);
            PumpShell(()=>player.PeakCount>0);
            PressKeys(dj,()=>player.ToggleButton.Focus(),0x09);
            Check(player.StopButton.IsKeyboardFocused,"Tab går från spela till stopp i spelaren");
            CheckFocusRing(dj,player.StopButton,"Spelaren");
            var background=((SW.Media.SolidColorBrush)dj.FindResource("SolidBackgroundFillColorBaseBrush")).Color;
            var hover=(SW.Media.SolidColorBrush)player.StopButton.GetValue(Ui.Button.MouseOverBorderBrushProperty);
            double contrast=Contrast(Blend(hover.Color,background),background);
            Check(contrast>=3,$"Spelarknapparnas hovringskant har kontrast {contrast:0.0}:1 i {named} tema");
            Check(player.ToggleButton.ActualWidth==40 && player.ToggleButton.ToolTip is string && player.StopButton.ToolTip is string,
                "Spelarknapparna är runda 40×40 med verktygstips");
            Check(Below(player,player.StopButton,player.WaveformView)==null && player.WaveformView.TranslatePoint(new(),player).X>=player.StopButton.TranslatePoint(new(player.StopButton.ActualWidth,0),player).X,
                "Den breda spelaren har vågformen till höger om knapparna");
            foreach(var table in Descendants<SW.Controls.DataGrid>(dj).Where(t=>t.Items.Count>0))table.SelectedIndex=0;
            var pill=(dj.TryFindResource("TreeViewItemSelectionIndicatorForeground") as SW.Media.SolidColorBrush)?.Color;
            Check(pill!=null && Descendants<SW.Controls.DataGrid>(dj).Where(t=>t.Items.Count>0).All(t=>SelectionPill(t.ItemContainerGenerator.ContainerFromIndex(0) as SW.Controls.Control)==pill),
                $"Skapa DJ set: markerad rad har bibliotekets accentlinje i {named} tema");
            view.List.List.SelectedIndex=0;view.List.List.UpdateLayout();
            Check(Descendants<SW.Controls.DataGrid>(dj).Where(t=>t.Items.Count>0).All(t=>TreeFill(t.ItemContainerGenerator.ContainerFromIndex(0) as SW.Controls.Control)) &&
                TreeFill(view.List.List.ItemContainerGenerator.ContainerFromIndex(0) as SW.Controls.Control),
                $"Markerade rader i musiklistan och Skapa DJ set har bibliotekets markeringsfyllning i {named} tema");
            CaptureDialog(dj,$"djset-{theme}");
            object Field(string name)=>typeof(DjSetWindow).GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(dj)!;
            if(dark){
                var tolerance=(SW.Controls.Slider)Field("tolerance");
                tolerance.Value=tolerance.Maximum;
                Check(((SW.Controls.TextBlock)Field("range")).Text.StartsWith("±50 %"),"BPM-toleransen går upp till ±50 %");
                tolerance.Value=tolerance.Maximum-1;
                Check(((SW.Controls.TextBlock)Field("range")).Text.StartsWith("±16 %"),"BPM-toleransen har steget ±16 %");
                tolerance.Value=1;
                var panel=(SW.Controls.Panel)typeof(DjSetWindow).GetMethod("EnergyPanel",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(dj,null)!;
                var margins=panel.Children.OfType<SW.Controls.Panel>().SelectMany(row=>row.Children.OfType<Ui.Button>()).ToArray();
                Check(margins.Length==3 && margins[0].Appearance==Ui.ControlAppearance.Primary,"Energi följer baslåten ±1 som standard");
                margins[2].RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
                var set=(System.Collections.IList)Field("set");
                int baseEnergy=set.Count==0?0:DjSetMatcher.Energy((DataRow)set[^1]!);
                var energies=(HashSet<int>)Field("energies");
                Check(margins[2].Appearance==Ui.ControlAppearance.Primary && energies.SetEquals(Enumerable.Range(1,10).Where(n=>baseEnergy==0 || Math.Abs(n-baseEnergy)<=3)),
                    $"Energi följer baslåten ±3 när marginalen väljs (bas {baseEnergy})");
                margins[0].RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            }
            CheckPlayerStatus((SW.Controls.DataGrid)Field("setGrid"),player,song,pill,$"Spellistan i Skapa DJ set ({named} tema)",$"player-status-djset-{theme}");
            Check(Descendants<MyLibrary.Shell.Player.PlayingIndicator>(dj.Hits.List).Any() || dj.Hits.List.Items.Count==0,"Träfflistan i Skapa DJ set har spelarstatus");
            var sources=(Ui.Button)Field("sources");
            sources.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            PumpShell(()=>dj.SourceTree.IsVisible);
            CapturePopup(dj.SourceTree,$"djset-source-{theme}");
            sources.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            var main=view.Player;
            CheckPlayerStatus(view.List.List,main,song,pill,$"Musiklistan ({named} tema)",$"player-status-list-{theme}");
            CaptureShell(shell,$"player-shell-empty-{theme}");
            main.LoadTrack(song);
            PumpShell(()=>main.PeakCount>0);
            Check(main.ActualHeight<=main.ActualWidth || Below(main,main.ToggleButton,main.WaveformView)==true,
                $"Den dockade spelaren lägger vågformen under knapparna när panelen är högre än bred ({main.ActualWidth:0}×{main.ActualHeight:0})");
            CaptureShell(shell,$"player-shell-{theme}");
            main.Stop();
        }
        finally{dj.Close();}
    }
}
