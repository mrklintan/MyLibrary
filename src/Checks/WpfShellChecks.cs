using Microsoft.Extensions.DependencyInjection;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.Shell;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;

internal partial class Checks
{
    static void CheckWpfShell(string temp,string sample)
    {
        var paths=new AppPaths(Path.Combine(temp,"WpfShell"));
        Directory.CreateDirectory(paths.Directory);
        var music=Directory.CreateDirectory(Path.Combine(paths.Directory,"Music")).FullName;
        var song=Path.Combine(music,"Wpf.mp3");
        File.Copy(sample,song);
        var db=new Library(paths.Database);
        db.Init();db.AddRoot(music);
        new Scanner(db).Run("",default);
        long parent=db.NewCollection("Mina set",null),child=db.NewCollection("Underbibliotek",parent);
        var duplicates=Directory.CreateDirectory(Path.Combine(paths.Directory,"Dubletter")).FullName;
        foreach(var name in new[]{"A.mp3","B.mp3"})File.Copy(sample,Path.Combine(duplicates,name));
        var original=new Settings {
            UiLanguage="sv",
            Dark=false,BackgroundScan=false,Folder=music,RootNames=new() {[music]="Min musik"},
            Bounds=new(80,90,1100,700),FloatBounds=new(180,160,360,540),
            Expanded=["",music],Text="Alice",Recursive=true,Rules=[new("Artist","Innehåller","Alice","OCH")],
            AdditionalSettings=new() {["FutureSetting"]=System.Text.Json.JsonSerializer.SerializeToElement("behåll")}
        };
        CheckShellProcess(paths,"MyLibrary · Music library");
        Check(Settings.Read(paths.Settings).UiLanguage=="en","Första starten använder engelska");
        foreach(var code in new[]{"en","es","sv"}){
            original.UiLanguage=code;
            original.Save(paths.Settings);
            CheckShellProcess(paths,code switch {"en"=>"MyLibrary · Music library","es"=>"MyLibrary · Biblioteca de música",_=>"MyLibrary · Musikbibliotek"});
            Check(Settings.Read(paths.Settings).UiLanguage==code,$"Språkvalet {code} finns kvar efter omstart");
            var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false};
            start.ArgumentList.Add("--wpf-dock");start.ArgumentList.Add(paths.Directory);start.ArgumentList.Add(code);
            using var dockProcess=System.Diagnostics.Process.Start(start)!;
            if(!dockProcess.WaitForExit(30000)){dockProcess.Kill(true);throw new TimeoutException("AvalonDock");}
            Check(dockProcess.ExitCode==0,$"AvalonDocks menyer efter omstart på {code}");
        }
        foreach(var mode in new[]{(Floating:true,AutoHide:true),(Floating:false,AutoHide:true)})
        {
            original.Floating=mode.Floating;original.AutoHideFolders=mode.AutoHide;
            original.Save(paths.Settings);
            CheckShellProcess(paths);
            var migrated=Settings.Load(paths.Settings);
            Check(migrated.Floating==mode.Floating && migrated.AutoHideFolders==!mode.Floating &&
                migrated.DockLayout.Contains("folders",StringComparison.Ordinal) && migrated.RootNames[music]=="Min musik",
                "Äldre flytande/nål-inställningar mappas utan att förlora biblioteksnamn");
        }
        original.Floating=false;original.AutoHideFolders=false;
        original.DockLayout="<trasig";
        original.Save(paths.Settings);
        CheckShellProcess(paths);
        var recovered=Settings.Load(paths.Settings);
        Check(recovered.DockLayout.Contains("folders",StringComparison.Ordinal) && recovered.RootNames[music]=="Min musik",
            "Felaktig panellayout ger standardlayout och ersätts vid nästa sparning");
        original.DockLayout="";
        File.WriteAllText(paths.Settings,"{trasig");
        CheckShellProcess(paths,"MyLibrary – startup failed",1);
        Check(File.ReadAllText(paths.Settings)=="{trasig","Felaktiga inställningar visas som startfel och skrivs inte över");
        original.Save(paths.Settings);
        void RunShell()
        {
            var application=new DesktopApplication {Paths=paths};
            Exception? failure=null;
            void Inspect()
            {
                // Inspect is queued at ApplicationIdle; awaits in the app must resume at normal priority while the checks pump.
                SynchronizationContext.SetSynchronizationContext(new SW.Threading.DispatcherSynchronizationContext(application.Dispatcher));
                try
                {
                PumpShell(()=>application.MainWindow is ShellWindow {IsLoaded:true});
                var host=(Microsoft.Extensions.Hosting.IHost)typeof(DesktopApplication)
                    .GetField("host",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(application)!;
                var settings=host.Services.GetRequiredService<ISettingsService>();
                var theme=host.Services.GetRequiredService<IThemeService>();
                var window=host.Services.GetRequiredService<ShellWindow>();
                var workspace=host.Services.GetRequiredService<LibraryWorkspace>();
                var model=host.Services.GetRequiredService<ShellViewModel>();
                var docking=host.Services.GetRequiredService<DockingService>();
                try
                {
                    PumpShell(()=>workspace.Folders.Count>0 && workspace.List.IsLoaded);
                    CheckHistoryButtons(window,model);
                    Check(model.SearchText=="Alice" && model.Recursive && settings.Current.Text=="Alice" && settings.Current.Recursive,
                        "Sparad söktext och Inkludera undermappar bevaras vid start");
                    Check(model.Status=="Klar","Statusraden visar Klar i viloläge");
                    var windowHandle=new SW.Interop.WindowInteropHelper(window).Handle;
                    CheckDpiContext(windowHandle,"Huvudfönstret");
                    var actualDpi=SW.Media.VisualTreeHelper.GetDpi(window);
                    Check(!theme.IsDark && ReferenceEquals(settings.Current,Field<Settings>(workspace,"state")),
                        "WPF och befintlig arbetsyta delar äldre inställningar utan datakopiering");
                    var area=Monitors.FromHandle(windowHandle).WorkingArea;
                    Check(Math.Abs(window.Width-Math.Min(area.Width/actualDpi.DpiScaleX,Math.Max(window.MinWidth,1100/actualDpi.DpiScaleX)))<1 &&
                        Math.Abs(window.Height-Math.Min(area.Height/actualDpi.DpiScaleY,Math.Max(window.MinHeight,700/actualDpi.DpiScaleY)))<1 &&
                        SW.PresentationSource.FromVisual(workspace.List)!=null,
                        "WPF återställer fönstret och visar bibliotekslistan");
                    FolderNode Node(string key)=>Flatten(model.Folders).Single(node=>node.Key==key);
                    Check(Node(music).Name=="Min musik" && Node(music).IsExpanded,
                        "WPF-trädet bevarar bibliotekens visningsnamn och expanderade grenar");
                    CheckFolderMenu((FolderPane)docking.Folder!.Content,model,music,"light");
                    CheckFolderMenu((FolderPane)docking.Folder!.Content,model,$"view:{-parent}|","light");
                    model.SelectFolderCommand.Execute(Node($"view:{-parent}|"));
                    PumpShell(()=>workspace.SelectedFolder==$"view:{-parent}|");
                    Check(workspace.BeginFolderDrag($"view:{-parent}|") && !workspace.CanDrop($"view:{-child}|"),
                        "WPF-trädet förhindrar att ett bibliotek flyttas in i sin egen undergren");
                    workspace.EndDrag();
                    Check(workspace.BeginFolderDrag($"view:{-child}|") && workspace.CanDrop(""),
                        "WPF-trädet återanvänder flyttreglerna för virtuella mappar");
                    workspace.Drop("");workspace.EndDrag();
                    Check(db.Collections().Single(item=>item.Id==child).ParentId==null,
                        "Flytt från WPF-trädet uppdaterar samma virtuella bibliotek");
                    model.SelectFolderCommand.Execute(Node(music));
                    PumpShell(()=>workspace.List.List.Items.Count==1);
                    Check(workspace.SelectedFolder==music,"WPF-trädets mappval laddar den befintliga listan");
                    CheckHorizontalWheel((FolderPane)docking.Folder!.Content,workspace.List.List);
                    var clipped=new SW.Controls.TextBlock{Text="Lång titel som inte får plats",Width=36,TextTrimming=SW.TextTrimming.CharacterEllipsis};
                    void LayoutTitle(){
                        clipped.Measure(new SW.Size(600,40));
                        clipped.Arrange(new SW.Rect(0,0,clipped.Width,40));
                    }
                    LayoutTitle();
                    Check(MyLibrary.Shell.Tracks.LibraryList.IsClipped(clipped),"Avkortad celltext får verktygstips");
                    clipped.Width=600;LayoutTitle();
                    Check(!MyLibrary.Shell.Tracks.LibraryList.IsClipped(clipped),"Breddad cell behöver inget verktygstips");
                    var physical=Node(music).Icon;
                    var virtualKey=$"view:{-parent}|";
                    Check(physical.Length>0 && Node(virtualKey).Icon.Length>0 && physical!=Node(virtualKey).Icon,"Olika ikoner för fysiskt och virtuellt bibliotek");
                    workspace.FolderMenu(music).Single(e=>e.Title=="Dölj bibliotek").Run!();
                    PumpShell(()=>workspace.List.List.Items.Count==0);
                    Check(!Flatten(model.Folders).Any(n=>n.Key==music) && Node(virtualKey).Name=="Mina set" &&
                        Settings.Read(paths.Settings).HiddenLibraries.Contains(music),"Dölj bibliotek sparas och filtrerar Alla bibliotek");
                    model.ShowLibraryCommand.Execute(model.HiddenLibraries.Single());
                    model.SelectFolderCommand.Execute(Node(music));
                    PumpShell(()=>workspace.List.List.Items.Count==1);
                    Check(!model.HasHiddenLibraries,"Visa dolt bibliotek återställer trädet och innehållet");
                    var searchBox=(SW.Controls.TextBox)window.FindName("SearchBox");
                    searchBox.Text="ingen sådan låt";
                    PumpShell(()=>workspace.List.List.Items.Count==0);
                    Check(model.Count=="0 filer","WPF-sökrutan filtrerar listan och visar antal");
                    searchBox.Text="";
                    PumpShell(()=>workspace.List.List.Items.Count==1 && model.Count=="1 fil");
                    int started=0;
                    ((MyLibrary.Shell.Player.PreviewPlayer)workspace.Player).Playing+=()=>started++;
                    PressKeys(window,()=>searchBox.Focus(),0x20);
                    PumpShell(()=>searchBox.Text==" ");
                    Check(started==0,"Mellanslag i WPF-sökrutan skrivs som text utan att starta uppspelning");
                    searchBox.Text="";
                    PumpShell(()=>workspace.List.List.Items.Count==1);
                    var ribbon=(Fluent.Ribbon)window.FindName("Commands");
                    Check(ribbon.Tabs.Select(item=>item.Header?.ToString()).SequenceEqual(["Bibliotek","Avancerad sökning","Visa"]) &&
                        !ribbon.AutomaticStateManagement,
                        "Fluent.Ribbon visar bibliotekets kommandon och delar inställningsfil");
                    {
                        var player=(MyLibrary.Shell.Player.PreviewPlayer)workspace.Player;
                        var list=workspace.List;var grid=list.List;
                        player.LoadTrack(song);
                        list.SetCurrent(list.Rows.First(),"Titel",true);
                        Check(WpfKey(grid,SW.Input.Key.Right) && player.Position>TimeSpan.Zero && list.CurrentField=="Titel",
                            "→ i huvudlistan spolar när en låt är laddad och behåller aktuell cell");
                        WpfKey(grid,SW.Input.Key.F2);
                        PumpShell(()=>list.Editor!=null);
                        Check(list.CurrentField=="Titel","F2 efter spolning redigerar samma cell");
                        var editable=list.VisibleColumns.Where(c=>Library.Editable(MyLibrary.Shell.Tracks.LibraryList.Name(c))).OrderBy(c=>c.DisplayIndex).ToList();
                        var next=MyLibrary.Shell.Tracks.LibraryList.Name(editable[editable.IndexOf(list.Column("Titel")!)+1]);
                        var first=list.Editor!;
                        WpfKey(first,SW.Input.Key.Tab);
                        PumpShell(()=>list.CurrentField==next && list.Editor!=null && list.Editor!=first);
                        Check(list.CurrentField==next,"Tab efter spolning går till nästa synliga redigerbara kolumn");
                        WpfKey(list.Editor!,SW.Input.Key.Escape);
                        PumpShell(()=>list.Editor==null);
                        var position=player.Position;
                        WpfKey(WpfVisuals<Fluent.RibbonTabItem>(ribbon).First(),SW.Input.Key.Right);
                        Check(player.Position==position,"→ i ribbonen spolar inte");
                        player.Stop();
                    }
                    model.Tab=1;
                    PumpShell(()=>WpfVisuals<Fluent.TextBox>(ribbon).Any());
                    model.RuleField="Titel";model.RuleValue="Wpf";
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.AddRule);
                    Check(settings.Current.Rules.Count==2 && model.RuleValue=="","Ribbonen lägger till sökregler via befintlig sökmotor");
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.UndoRule);
                    Check(settings.Current.Rules.SequenceEqual(original.Rules) && model.RuleValue=="Wpf" && model.RuleField=="Titel" &&
                        WpfVisuals<Fluent.TextBox>(ribbon).Single().Text=="Wpf",
                        "Ångra i ribbonen återställer regelns inmatningsvärden");
                    Check(model.RuleJoins.SequenceEqual(["OCH","ELLER","INTE"]) &&
                        model.RuleModes.SequenceEqual(["Innehåller","Innehåller inte","Börjar med","Är exakt"]),
                        "Ribbonen erbjuder INTE och Innehåller inte för text");
                    var joinBox=WpfVisuals<Fluent.ComboBox>(ribbon).Single(b=>Equals(b.SelectedValue,"OCH"));
                    var dockManager=(DockingManager)window.FindName("Docking");
                    var previousTable=workspace.List.Table;
                    model.RuleField="Filnamn";model.RuleValue="Wpf";
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.AddRule);
                    PumpShell(()=>workspace.List.Table is {Rows.Count:1} table && table!=previousTable);
                    foreach(var (language,expected) in new[]{("en","And"),("es","Y"),("sv","Och")}){
                        settings.Current.UiLanguage=language;
                        settings.Save();
                        UiText.Current.Apply(language);
                        window.UpdateLayout();
                        PumpShell(()=>true);
                        CheckDockMenus(dockManager,language);
                        CheckModuleMatchesList(paths,music,workspace.List.Table!,language);
                        var labels=WpfVisuals<SW.Controls.TextBlock>(joinBox).Select(t=>t.Text).Concat(WpfVisuals<SW.Controls.TextBox>(joinBox).Select(t=>t.Text)).ToArray();
                        Check(Equals(joinBox.SelectedValue,"OCH") && labels.Contains(expected),$"Synligt villkor {expected} i ribbonen ({joinBox.Text}, {string.Join(", ",labels)})");
                    }
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.UndoRule);
                    model.RuleField="Titel";
                    model.RuleJoin="INTE";model.RuleMode="Börjar med";
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.AddRule);
                    Check(model.RulePreview.Contains("Och Inte ([Titel]"),"INTE visas i aktiva sökregler");
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.UndoRule);
                    Check(model.RuleJoin=="INTE" && model.RuleMode=="Börjar med","Ångra steg återställer INTE och jämförelsen");
                    model.RuleJoin="OCH";
                    model.RuleField="Storlek";model.RuleMode="Större än";model.RuleValue="10,5 MB";
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.AddRule);
                    model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.UndoRule);
                    Check(model.RuleMode=="Större än" && model.RuleValue=="10,5 MB" &&
                        model.RuleModes.Contains("Mindre än"),"Storlek har numeriska jämförelser och regeln kan ångras");
                    model.RuleField="Ändrad";model.RuleValue="2026-02-30";
                    var calendarMenu=WpfVisuals<Fluent.DropDownButton>(ribbon).Single(b=>b.Header?.ToString()=="Kalender");
                    Check(calendarMenu.IsVisible && !model.ExecuteWorkspaceCommand.CanExecute(WorkspaceCommand.AddRule) &&
                        model.RuleWarning.Length>0,"Ogiltigt datum ger hjälp och kan inte läggas till");
                    model.RuleMode="Nyare än";
                    var calendar=(SW.Controls.Calendar)calendarMenu.Items[0];
                    calendarMenu.IsDropDownOpen=true;
                    PumpShell(()=>calendar.IsVisible);
                    calendar.SelectedDate=new DateTime(2026,3,29);
                    PumpShell(()=>!calendarMenu.IsDropDownOpen);
                    Check(model.RuleValue=="2026-03-29" && model.ExecuteWorkspaceCommand.CanExecute(WorkspaceCommand.AddRule) &&
                        WpfVisuals<Fluent.ComboBox>(ribbon).Any(b=>Equals(b.SelectedValue,"Nyare än")),
                        "Kalendern fyller i datum och ribbonen visar rätt jämförelse");
                    model.RuleField="Titel";
                    Check(!calendarMenu.IsVisible && model.RuleMode=="Innehåller","Textfält återställer textjämförelser");
                    model.RuleValue="pågående inmatning";
                    workspace.SetBackgroundScan(true);workspace.SetBackgroundScan(false);
                    Check(model.RuleValue=="pågående inmatning","Skanningsstatus avbryter inte inmatning i ribbonen");
                    model.Tab=2;
                    PumpShell(()=>WpfVisuals<Fluent.DropDownButton>(ribbon).Any(item=>item.Header?.ToString()=="Kolumner" && item.IsVisible));
                    workspace.FolderMenu(virtualKey).Single(e=>e.Title=="Dölj bibliotek").Run!();
                    var hiddenButton=WpfVisuals<Fluent.DropDownButton>(ribbon).Single(item=>Equals(item.Header,"Dolda bibliotek"));
                    hiddenButton.IsDropDownOpen=true;
                    PumpShell(()=>hiddenButton.ItemContainerGenerator.ContainerFromIndex(0) is SW.DependencyObject item &&
                        WpfVisuals<Fluent.MenuItem>(item).Any());
                    var restoreItem=WpfVisuals<Fluent.MenuItem>(hiddenButton.ItemContainerGenerator.ContainerFromIndex(0)).Single();
                    Check(Equals(restoreItem.Header,"Mina set") && !Flatten(model.Folders).Any(n=>n.Key==virtualKey),"Dold virtuell rot finns i menyn Visa");
                    restoreItem.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.MenuItem.ClickEvent));
                    hiddenButton.IsDropDownOpen=false;
                    PumpShell(()=>!model.HasHiddenLibraries);
                    Check(Node(virtualKey).Name=="Mina set" && workspace.SelectedFolder==music,"Visa återställer virtuell rot utan att flytta markeringen");
                    var columnButton=WpfVisuals<Fluent.DropDownButton>(ribbon).Single(item=>item.Header?.ToString()=="Kolumner");
                    columnButton.IsDropDownOpen=true;
                    PumpShell(()=>columnButton.ItemContainerGenerator.ContainerFromIndex(0) is SW.DependencyObject container &&
                        WpfVisuals<Fluent.MenuItem>(container).Any());
                    var column=model.Columns.First(item=>item.Visible && item.CanToggle);
                    var menuItem=WpfVisuals<Fluent.MenuItem>(columnButton.ItemContainerGenerator
                        .ContainerFromIndex(model.Columns.ToList().IndexOf(column))).Single();
                    Check(menuItem.IsCheckable && menuItem.Header?.ToString()==column.Name && menuItem.IsChecked,
                        "Ribbonens kolumnmeny visar bundna, kryssbara kolumnnamn");
                    menuItem.IsChecked=false;
                    Check(!workspace.Columns.Single(item=>item.Name==column.Name).Visible,"Ribbonens kolumnmeny ändrar befintlig lista");
                    columnButton.IsDropDownOpen=false;
                    model.Columns.Single(item=>item.Name==column.Name).Visible=true;
                    model.RibbonMinimized=true;
                    Check(ribbon.IsMinimized,"Fluent.Ribbon kan minimeras");
                    model.RibbonMinimized=false;model.Tab=2;
                    model.ToggleAutoHideCommand.Execute(null);
                    PumpShell(()=>docking.Folder!.IsAutoHidden);
                    model.ShowFoldersCommand.Execute(null);
                    PumpShell(()=>WpfVisuals<LayoutAutoHideWindowControl>(window).Any(item=>item.IsVisible));
                    var anchor=WpfVisuals<LayoutAnchorControl>(window).Single(item=>item.Model==docking.Folder);
                    anchor.RaiseEvent(new SW.Input.MouseEventArgs(SW.Input.Mouse.PrimaryDevice,0) {RoutedEvent=SW.UIElement.MouseEnterEvent});
                    PumpShell(()=>WpfVisuals<LayoutAutoHideWindowControl>(window).Any(item=>item.IsVisible));
                    Check(docking.Folder!.IsAutoHidden,"AvalonDock visar den automatiskt dolda mappanelen med den hostade listan kvar");
                    model.ToggleDockCommand.Execute(null);
                    PumpShell(()=>application.Windows.OfType<LayoutAnchorableFloatingWindowControl>().Any());
                    var floating=application.Windows.OfType<LayoutAnchorableFloatingWindowControl>().Single();
                    Check(Math.Abs(floating.Width-Math.Max(280,360/actualDpi.DpiScaleX))<1 &&
                        Math.Abs(floating.Height-Math.Max(300,540/actualDpi.DpiScaleY))<1,
                        "Frigjord mappanel återställer befintliga fönstermått");
                    var light=window.Background.ToString();
                    theme.Apply(ThemeMode.Dark,theme.Accent);
                    PumpShell(()=>window.Background.ToString()!=light);
                    var dark=window.Background.ToString();
                    Check(ribbon.TryFindResource("Fluent.Ribbon.Brushes.RibbonTabControl.Content.Background").ToString()==
                        window.TryFindResource("SolidBackgroundFillColorSecondaryBrush").ToString() &&
                        window.TryFindResource(AvalonDock.Themes.VS.Themes.ResourceKeys.ToolWindowCaptionActiveBackground).ToString()==
                        window.TryFindResource("SolidBackgroundFillColorTertiaryBrush").ToString(),
                        "Ribbon och dockningspaneler använder det aktuella WPF-UI-temats färger");
                    Check(theme.IsDark && settings.Current.Dark && floating.Background.ToString()==dark,
                        "Temaväxling uppdaterar huvudfönstret och den frigjorda mappanelen");
                    var floatingPane=(FolderPane)docking.Folder!.Content;
                    PumpShell(()=>floatingPane.IsVisible && floatingPane.ActualHeight>200);
                    Check(SW.PresentationSource.FromVisual(floatingPane) is SW.Interop.HwndSource source &&
                        GetAncestor(source.Handle,2)==new SW.Interop.WindowInteropHelper(floating).Handle && floatingPane.ActualWidth>200,
                        "Den frigjorda AvalonDock-panelen innehåller det synliga biblioteksträdet");
                    CaptureShell(window,"shell-dark");
                    CaptureShell(floating,"folders-dark");
                    model.Tab=0;CaptureShell(window,"library-dark");
                    CheckDpiContext(new SW.Interop.WindowInteropHelper(floating).Handle,"Den flytande mappanelen");
                    foreach(var tab in new[]{0,2}){model.Tab=tab;ribbon.UpdateLayout();CheckRibbonText(ribbon);}
                    model.Tab=1;CaptureShell(window,"search-dark");model.Tab=2;
                    theme.Apply(ThemeMode.Light,theme.Accent);
                    PumpShell(()=>window.Background.ToString()!=dark);
                    Check(!theme.IsDark && window.Background.ToString()!=dark,
                        "Ljust tema uppdateras utan omstart");
                    CaptureShell(window,"shell-light");
                    CaptureShell(floating,"folders-light");
                    var dj=new MyLibrary.Shell.DjSet.DjSetWindow(db,song,workspace.Folders,workspace.SelectedFolder,settings.Current,CreateAudio);
                    Invoke(workspace,"ShowDjSet",dj);
                    PumpShell(()=>dj.IsVisible);
                    Check(dj.IsVisible && new SW.Interop.WindowInteropHelper(dj).Owner==new SW.Interop.WindowInteropHelper(window).Handle,
                        "DJ-set öppnas som WPF-fönster ägt av skalet");
                    CheckDpiContext(new SW.Interop.WindowInteropHelper(dj).Handle,"DJ-set-fönstret");
                    CheckMonitorDpi(window,floating,dj);
                    dj.Close();
                    floating.Close();
                    PumpShell(()=>docking.Folder.IsHidden);
                    model.ShowFoldersCommand.Execute(null);
                    PumpShell(()=>docking.Folder.IsVisible);
                    if(docking.Folder.IsFloating)model.ToggleDockCommand.Execute(null);
                    PumpShell(()=>!docking.Folder.IsFloating && docking.Folder.IsVisible);
                    var playerPane=docking.Player!;
                    Check(playerPane.Content==workspace.Player &&
                        playerPane.IsVisible && !playerPane.CanHide && playerPane.CanFloat && playerPane.CanAutoHide &&
                        !ReferenceEquals(playerPane.Parent,docking.Folder.Parent),
                        "Spelaren har en egen dockningspanel i skalet, skild från mappanelen även efter frigöring och dockning");
                    playerPane.Float();
                    LayoutAnchorableFloatingWindowControl? PlayerWindow()=>application.Windows.OfType<LayoutAnchorableFloatingWindowControl>()
                        .SingleOrDefault(w=>w.IsVisible && w.Model.Descendents().Contains(playerPane));
                    PumpShell(()=>playerPane.IsFloating && PlayerWindow()!=null);
                    CheckPlayerDrop(window,PlayerWindow()!);
                    PumpShell(()=>!playerPane.IsFloating && playerPane.IsVisible);
                    Check(playerPane.Content==workspace.Player && playerPane.FindParent<LayoutPanel>() is {Orientation:SW.Controls.Orientation.Vertical} stack &&
                        stack.Children.First() is LayoutDocumentPane && !stack.Descendents().Contains(docking.Folder),
                        "Spelaren kan släppas under Musikbibliotek utan att sträcka sig under mappträdet");
                    playerPane.Float();
                    PumpShell(()=>playerPane.IsFloating && PlayerWindow()!=null);
                    playerPane.Dock();
                    PumpShell(()=>!playerPane.IsFloating && playerPane.IsVisible);
                    Check(playerPane.Content==workspace.Player && !ReferenceEquals(playerPane.Parent,docking.Folder.Parent),
                        "Spelarpanelen kan frigöras och dockas tillbaka med spelaren kvar");
                    CaptureShell(window,"shell-docked-light");CaptureStatusBar(window,model,"status-light");CheckListSurfaces(window,workspace,false);CheckAreaDialogs(window,workspace,parent,false);CheckToolWindows(window,workspace,db,duplicates,false);CheckDjWindow(window,workspace,db,song,false);
                    theme.Apply(ThemeMode.Dark,theme.Accent);
                    PumpShell(()=>theme.IsDark);
                    CaptureShell(window,"shell-docked-dark");CaptureStatusBar(window,model,"status-dark");CheckListSurfaces(window,workspace,true);CheckAreaDialogs(window,workspace,parent,true);CheckToolWindows(window,workspace,db,duplicates,true);CheckDjWindow(window,workspace,db,song,true);CheckFolderMenu((FolderPane)docking.Folder!.Content,model,$"view:{-parent}|","dark");CheckFolderMenu((FolderPane)docking.Folder!.Content,model,music,"dark");
                    PumpShell(()=>workspace.List.Table is {Rows.Count:>0});
                    CheckListScale(workspace);CheckKeySort(workspace);
                    CheckListDpi(window,workspace.List);
                    CheckRibbonDpi(window,ribbon,model);
                    CheckThemeModes(window,theme,settings);
                    CheckMessageDialog(window,true);
                    model.Tab=0;
                    var settingsDialog=OnWpfDialog("Inställningar",dialog=>CheckSettingsWindow(dialog,theme,paths,workspace,docking));
                    PressKeys(window,()=>searchBox.Focus(),0x12,0x56,0x49); // Alt, V, I
                    settingsDialog();
                    Check(model.Tab==2 && !theme.IsDark && WpfDialog("Inställningar")==null,
                        "Alt → V → I öppnar Inställningar via ribbonens KeyTips även med fokus i sökrutan");
                    Check(!WpfVisuals<Fluent.Button>(ribbon).Any(button=>button.Header?.ToString()?.Contains("tema",StringComparison.OrdinalIgnoreCase)==true) &&
                        WpfVisuals<Fluent.Button>(ribbon).Any(button=>button.Header?.ToString()=="Inställningar…" && Fluent.KeyTip.GetKeys(button)=="I"),
                        "Temaknappen är borta ur ribbonen och Visa har Inställningar… med KeyTip I");
                    CheckUndoShell(window,workspace,model,theme);
                    playerPane=docking.Player!;
                    model.ToggleAutoHideCommand.Execute(null);model.RibbonMinimized=true;
                    PumpShell(()=>docking.Folder.IsAutoHidden);
                    playerPane.ToggleAutoHide();
                    PumpShell(()=>playerPane.IsAutoHidden);
                    playerPane.CanDockAsTabbedDocument=false; // Simulate an older saved layout.
                    window.Left=130;window.Top=110;window.Width=1120;window.Height=720;
                }
                finally{ClosePopups();window.Close();}
                var restored=Settings.Load(paths.Settings);
                Check(!restored.Dark && restored.AutoHideFolders && !restored.Floating && restored.RibbonMinimized &&
                    restored.DockLayout.Contains("folders",StringComparison.Ordinal) &&
                    restored.DockLayout.Contains("\"player\"",StringComparison.Ordinal) &&
                    restored.RootNames[music]=="Min musik" && restored.Rules.SequenceEqual(original.Rules) &&
                    restored.AdditionalSettings?["FutureSetting"].GetString()=="behåll" &&
                    restored.ShellPlacement is {Width:>0,Height:>0} &&
                    Math.Abs(restored.ShellPlacement.Width-1120)<=1 && Math.Abs(restored.ShellPlacement.Height-720)<=1 &&
                    db.Query(music,true,[]).Rows.Count==1,
                    "WPF sparar tema och layout utan att tappa sökregler, rotnamn eller biblioteksdata");
                var restoredDock=new DockingService(settings,theme,Microsoft.Extensions.Logging.Abstractions.NullLogger<DockingService>.Instance);
                restoredDock.Initialize(new DockingManager(),new object(),new object(),new object());
                Check(restoredDock.AutoHide && !restoredDock.Floating && restoredDock.Player is {IsAutoHidden:true,CanDockAsTabbedDocument:true},
                    "AvalonDock återläser sin sparade layout och kopplar panelinnehållet via stabila id:n");
                var older=new DockingManager {Layout=new LayoutRoot {RootPanel=new LayoutPanel {Children={
                    new LayoutAnchorablePane(new LayoutAnchorable {ContentId="folders",Content=new object()}),
                    new LayoutDocumentPane(new LayoutDocument {ContentId="workspace",Content=new object()})}}}};
                using(var writer=new StringWriter())
                {
                    new AvalonDock.Serializer.Xml.XmlLayoutSerializer(older).Serialize(writer);
                    settings.Current.DockLayout=writer.ToString();
                }
                var fallbackDock=new DockingService(settings,theme,Microsoft.Extensions.Logging.Abstractions.NullLogger<DockingService>.Instance);
                var playerContent=new object();
                fallbackDock.Initialize(new DockingManager(),new object(),new object(),playerContent);
                Check(fallbackDock.Player is {IsVisible:true,IsAutoHidden:false} fallbackPlayer && fallbackPlayer.Content==playerContent &&
                    fallbackDock.Folder?.IsVisible==true,
                    "En äldre layout utan spelarpanel faller tillbaka på standardlayouten med spelaren dockad");
                }
                catch(Exception ex){failure=ex;Console.Error.WriteLine(ex);application.Shutdown();}
            }
            application.Dispatcher.BeginInvoke(SW.Threading.DispatcherPriority.ApplicationIdle,new Action(Inspect));
            application.Run();
            if(failure==null)CheckNoPopups("efter WPF-skalets kontroller");
            if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
        RunShell();
    }

    static void RunWpfShellChecks(string temp,string sample)
    {
        var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) {UseShellExecute=false};
        start.ArgumentList.Add("--wpf-shell");start.ArgumentList.Add(temp);start.ArgumentList.Add(sample);
        var clock=System.Diagnostics.Stopwatch.StartNew();
        using var process=System.Diagnostics.Process.Start(start)!;
        try
        {
            // Capturing every surface at three scales takes several minutes, so the limit is generous; a timeout is reported as such.
            bool exited=process.WaitForExit(TimeSpan.FromMinutes(15));
            Console.WriteLine($"WPF-skalets process: {clock.Elapsed.TotalSeconds:0} s");
            Check(exited,"WPF-skalets kontroller blir klara inom 15 minuter");
            Check(process.ExitCode==0,"WPF-skalets kontroller avslutas i egen STA-process med eget Application-objekt");
        }
        finally{if(!process.HasExited){process.Kill(true);process.WaitForExit();}}
    }

    // The tree's WPF context menu shows the workspace commands once per opening, with an open submenu where one exists.
    static void CheckFolderMenu(FolderPane pane,ShellViewModel model,string key,string theme)
    {
        var node=Flatten(model.Folders).Single(item=>item.Key==key);
        model.SelectFolderCommand.Execute(node);
        PumpShell(()=>pane.Folders.SelectedItem==node || pane.Folders.ItemContainerGenerator.ContainerFromItem(node)==null);
        int count=0;
        for(int pass=0;pass<2;pass++)
        {
            Check(WpfKey(pane.Folders,SW.Input.Key.Apps) && pane.Menu is {} menu,"Appstangenten öppnar mappträdets snabbmeny");
            PumpShell(()=>pane.Menu!.IsOpen && SW.PresentationSource.FromVisual(pane.Menu) is {RootVisual:SW.FrameworkElement {ActualWidth:>0}});
            var titles=pane.Menu!.Items.OfType<SW.Controls.MenuItem>().Select(item=>(string)item.Header).ToArray();
            Check(titles.Length>0 && titles.SequenceEqual(pane.Menu.Items.OfType<SW.Controls.MenuItem>().Select(item=>(string)item.Header).Distinct()) &&
                (pass==0 || titles.Length==count) && pane.Menu.Items.OfType<SW.Controls.MenuItem>().All(item=>item.Icon is Wpf.Ui.Controls.SymbolIcon),
                $"Mappträdets snabbmeny har samma poster med ikoner vid upprepad öppning ({key}: {string.Join(", ",titles)})");
            count=titles.Length;
            if(pass==1)
            {
                var parent=pane.Menu.Items.OfType<SW.Controls.MenuItem>().FirstOrDefault(item=>item.HasItems);
                string name=key.StartsWith("view:",StringComparison.Ordinal)?"collection":"folder";
                if(parent!=null){parent.IsSubmenuOpen=true;PumpShell(()=>parent.IsSubmenuOpen);}
                var clipped=WpfVisuals<SW.Controls.TextBlock>(pane.Menu).Where(text=>{
                    double shown=text.ActualWidth;text.Measure(new SW.Size(double.PositiveInfinity,double.PositiveInfinity));
                    return text.DesiredSize.Width>shown+0.5;}).Select(text=>text.Text+" "+text.ActualWidth+"<"+text.DesiredSize.Width).ToArray();
                Check(clipped.Length==0,$"Mappträdets snabbmeny klipper ingen text ({string.Join(", ",clipped)})");
                CapturePopup(pane.Menu,$"tree-{name}-{theme}");
                if(parent!=null && Descendants<SW.Controls.Primitives.Popup>(parent).FirstOrDefault()?.Child is SW.FrameworkElement sub)
                {
                    CapturePopup(sub,$"tree-{name}-submenu-{theme}");
                }
                if(parent!=null)parent.IsSubmenuOpen=false;
            }
            pane.Menu.IsOpen=false;
        }
    }
    static IEnumerable<FolderNode> Flatten(IEnumerable<FolderNode> nodes)
    {
        foreach(var node in nodes){yield return node;foreach(var child in Flatten(node.Children))yield return child;}
    }
    // Dock() bypasses AvalonDock's hit testing. Exercise the actual drop area and bottom panel target instead.
    static void CheckPlayerDrop(ShellWindow window,LayoutAnchorableFloatingWindowControl floating)
    {
        var manager=WpfVisuals<DockingManager>(window).Single();
        var host=typeof(DockingManager).GetInterface("IOverlayWindowHost")!;
        var areas=(IEnumerable<object>)host.GetMethod("GetDropAreas")!.Invoke(manager,[floating])!;
        var pane=areas.OfType<DropArea<LayoutDocumentPaneControl>>().SingleOrDefault();
        Check(pane!=null,"Musikbibliotek är en släppyta när spelaren dras");
        var targetType=typeof(DockingManager).Assembly.GetType("AvalonDock.Controls.DocumentPaneDropAsAnchorableTarget",true)!;
        var target=Activator.CreateInstance(targetType,Private|System.Reflection.BindingFlags.Public,null,
            [pane!.AreaElement,SW.Rect.Empty,DropTargetType.DocumentPaneDockAsAnchorableBottom],null);
        targetType.GetMethod("Drop",[typeof(LayoutFloatingWindow)])!.Invoke(target,[floating.Model]);
        manager.Layout.CollectGarbage();
        host.GetMethod("HideOverlayWindow")!.Invoke(manager,null);
    }

    static IEnumerable<T> WpfVisuals<T>(SW.DependencyObject parent) where T:SW.DependencyObject
    {
        if(parent is T match)yield return match;
        for(int i=0;i<SW.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
            foreach(var child in WpfVisuals<T>(SW.Media.VisualTreeHelper.GetChild(parent,i)))yield return child;
    }
    // Checkprocessen får inte förgrunden av Windows, så tangenterna postas till fönstret med tangentbordsfokus
    // och går genom samma meddelandeloop som verklig inmatning. Alt skickas som systemtangent, övriga släppta.
    static void PressKeys(SW.Window window,Action focus,params byte[] keys)
    {
        window.Activate();
        PumpShell(()=>window.IsActive);
        focus();
        foreach(var key in keys){
            var (down,up)=key==0x12?(0x104u,0x105u):(0x100u,0x101u);
            PostMessage(GetFocus(),down,key,1);
            PumpDispatcher();
            PostMessage(GetFocus(),up,key,unchecked((nint)0xC0000001));
            PumpDispatcher();
        }
    }
    // Raises the routed mouse events on the cell; the DataGrid and workspace class handlers run as for a click, without the cursor or focus.
    static void ListMouse(MyLibrary.Shell.Tracks.LibraryList list,System.Data.DataRowView row,string column,bool down)
    {
        list.List.ScrollIntoView(row,list.Column(column));list.List.UpdateLayout();
        var cell=WpfVisuals<SW.Controls.DataGridCell>(list.List).Single(c=>c.DataContext==row && c.Column==list.Column(column));
        SW.Input.MouseButtonEventArgs Args(SW.RoutedEvent routed){
            var args=new SW.Input.MouseButtonEventArgs(SW.Input.Mouse.PrimaryDevice,Environment.TickCount,SW.Input.MouseButton.Left){RoutedEvent=routed};
            typeof(SW.Input.MouseButtonEventArgs).GetProperty("ClickCount")!.SetValue(args,1);
            return args;
        }
        var preview=Args(down?SW.Input.Mouse.PreviewMouseDownEvent:SW.Input.Mouse.PreviewMouseUpEvent);
        cell.RaiseEvent(preview);
        if(!preview.Handled)cell.RaiseEvent(Args(down?SW.Input.Mouse.MouseDownEvent:SW.Input.Mouse.MouseUpEvent));
    }
    // Raises the routed key events directly on the element, so the step does not depend on foreground or keyboard focus.
    static bool WpfKey(SW.UIElement target,SW.Input.Key key)
    {
        // A closed or not yet shown popup has no source of its own; routing only needs one.
        var source=SW.PresentationSource.FromVisual(target)??SW.PresentationSource.CurrentSources.OfType<SW.PresentationSource>().First();
        var preview=new SW.Input.KeyEventArgs(SW.Input.Keyboard.PrimaryDevice,source,0,key){RoutedEvent=SW.Input.Keyboard.PreviewKeyDownEvent};
        target.RaiseEvent(preview);
        if(preview.Handled)return true;
        var down=new SW.Input.KeyEventArgs(SW.Input.Keyboard.PrimaryDevice,source,0,key){RoutedEvent=SW.Input.Keyboard.KeyDownEvent};
        target.RaiseEvent(down);
        return down.Handled;
    }
    // Endast WPF:s meddelandeloop som i appen.
    static void PumpDispatcher()
    {
        var frame=new SW.Threading.DispatcherFrame();
        SW.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(SW.Threading.DispatcherPriority.Background,new Action(()=>frame.Continue=false));
        SW.Threading.Dispatcher.PushFrame(frame);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetFocus();
    static void PumpShell(Func<bool> ready)
    {
        var deadline=Environment.TickCount64+10000;
        do
        {
            var frame=new SW.Threading.DispatcherFrame();
            SW.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(SW.Threading.DispatcherPriority.Background,
                new Action(()=>frame.Continue=false));
            SW.Threading.Dispatcher.PushFrame(frame);
            if(ready())return;
            Thread.Sleep(10);
        }while(Environment.TickCount64<deadline);
        throw new TimeoutException("WPF-fönstret nådde inte förväntat läge.");
    }
    static void CaptureShell(SW.Window window,string name)
    {
        var directory=Environment.GetEnvironmentVariable("MYLIBRARY_CAPTURE_DIRECTORY");
        if(string.IsNullOrEmpty(directory))return;
        Directory.CreateDirectory(directory);
        SettleWpfRender();
        var dpi=SW.Media.VisualTreeHelper.GetDpi(window);
        var handle=new SW.Interop.WindowInteropHelper(window).Handle;
        var image=new SW.Media.DrawingVisual();
        using(var context=image.RenderOpen())
        {
            context.DrawImage(RenderWpf(window,window.ActualWidth,window.ActualHeight,dpi),new SW.Rect(0,0,window.ActualWidth,window.ActualHeight));
            // AvalonDock hosts floating and auto-hide content in child HWNDs.
            foreach(var source in SW.PresentationSource.CurrentSources.OfType<SW.Interop.HwndSource>()
                .Where(source=>source.Handle!=handle && GetAncestor(source.Handle,2)==handle).ToArray())
            {
                if(source.RootVisual is not SW.FrameworkElement {IsVisible:true,ActualWidth:>0,ActualHeight:>0} root)continue;
                var origin=window.PointFromScreen(root.PointToScreen(new SW.Point()));
                context.DrawImage(RenderWpf(root,root.ActualWidth,root.ActualHeight,dpi),new SW.Rect(origin,new SW.Size(root.ActualWidth,root.ActualHeight)));
            }
        }
        SavePng(RenderWpf(image,window.ActualWidth,window.ActualHeight,dpi),Path.Combine(directory,name+".png"));
    }
    static void SettleWpfRender()
    {
        var frame=new SW.Threading.DispatcherFrame();
        var timer=new SW.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(350)};
        timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
        timer.Start();
        SW.Threading.Dispatcher.PushFrame(frame);
    }
    static SW.Media.Imaging.BitmapSource RenderWpf(SW.Media.Visual visual,double width,double height,SW.DpiScale dpi)
    {
        var image=new SW.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*dpi.DpiScaleX),
            (int)Math.Ceiling(height*dpi.DpiScaleY),96*dpi.DpiScaleX,96*dpi.DpiScaleY,SW.Media.PixelFormats.Pbgra32);
        image.Render(visual);
        return image;
    }
    static void SavePng(SW.Media.Imaging.BitmapSource image,string path)
    {
        var encoder=new SW.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(SW.Media.Imaging.BitmapFrame.Create(image));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream=File.Create(path);
        encoder.Save(stream);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern nint GetAncestor(nint window,uint flags);
    static void CheckHorizontalWheel(FolderPane folders,SW.Controls.DataGrid grid)
    {
        var tree=WpfVisuals<SW.Controls.TreeView>(folders).Single();
        var item=WpfVisuals<SW.Controls.TreeViewItem>(tree).First();
        var width=item.MinWidth;
        var selection=grid.SelectedItem;
        var folder=tree.SelectedItem;
        try{
            item.MinWidth=tree.ActualWidth+400;
            tree.UpdateLayout();
            var left=WpfVisuals<SW.Controls.ScrollViewer>(tree).First();
            var right=WpfVisuals<SW.Controls.ScrollViewer>(grid).First();
            Check(left.ScrollableWidth>=48 && right.ScrollableWidth>=48,"Båda biblioteken har innehåll att rulla i sidled");
            void Wheel(SW.Controls.ScrollViewer viewer,uint message,int delta,int keys=0)
            {
                var source=(SW.Interop.HwndSource)SW.PresentationSource.FromVisual(viewer);
                var point=viewer.PointToScreen(new SW.Point(35,35));
                SendMessage(source.Handle,message,(delta<<16)|keys,((int)point.Y<<16)|((int)point.X & 0xffff));
                viewer.UpdateLayout();
            }
            foreach(var (target,other) in new[]{(left,right),(right,left)}){
                double y=target.VerticalOffset;
                Wheel(target,0x020E,120);
                Check(target.HorizontalOffset>0 && other.HorizontalOffset==0 && target.VerticalOffset==y,
                    $"Sidledshjulet rullar bara biblioteket under pekaren ({target.TemplatedParent?.GetType().Name})");
                Wheel(target,0x020E,-120);
                Check(target.HorizontalOffset==0,"Sidledshjulet rullar tillbaka åt vänster");
                Wheel(target,0x020A,-120,4);
                Check(target.HorizontalOffset>0 && target.VerticalOffset==y,"Skift och hjul nedåt rullar åt höger");
                Wheel(target,0x020A,120,4);
                Check(target.HorizontalOffset==0,"Skift och hjul uppåt rullar åt vänster");
            }
            Check(grid.SelectedItem==selection && tree.SelectedItem==folder,"Sidrullning bevarar mapp och låtval");
        }finally{item.MinWidth=width;tree.UpdateLayout();}
    }

    static int CheckDockStartup(string directory,string language)
    {
        var application=new DesktopApplication {Arguments=["--data-directory",directory]};
        bool passed=false;
        application.Dispatcher.BeginInvoke(SW.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
            try{
                PumpShell(()=>application.MainWindow is ShellWindow {IsLoaded:true});
                CheckDockMenus((DockingManager)application.MainWindow.FindName("Docking"),language);
                passed=true;
                application.MainWindow.Close();
            }catch(Exception ex){Console.Error.WriteLine(ex);application.Shutdown(1);}
        }));
        return application.Run()==0 && passed?0:1;
    }

    static void CheckDockMenus(DockingManager manager,string language)
    {
        var resources=new System.Resources.ResourceManager("AvalonDock.Properties.Resources",typeof(DockingManager).Assembly);
        foreach(var (menu,prefix,count) in new[]{(manager.AnchorableContextMenu,"Anchorable_",6),(manager.DocumentContextMenu,"Document_",9)}){
            var items=menu?.Items.OfType<SW.Controls.MenuItem>().ToArray()??[];
            Check(items.Length==count && items.All(item=>{
                var name=SW.Data.BindingOperations.GetBinding(item,SW.Controls.MenuItem.CommandProperty)!.Path.Path;
                string? expected=name=="DetachToWindowCommand"
                    ?language switch {"es"=>"Ventana","sv"=>"Fönster",_=>"Window"}
                    :resources.GetString(prefix+name[..^7],new System.Globalization.CultureInfo(language))?.Trim();
                return item.Header is string header && header==expected;
            }),$"AvalonDock {prefix} på {language}: {string.Join(", ",items.Select(item=>item.Header))}");
        }
    }

    static void CheckModuleMatchesList(AppPaths paths,string folder,System.Data.DataTable table,string language)
    {
        var start=new System.Diagnostics.ProcessStartInfo("powershell.exe"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=System.Text.Encoding.UTF8
        };
        // Windows PowerShell must discover its own built-in modules even when launched from pwsh.
        start.Environment.Remove("PSModulePath");
        start.Environment["TestModule"]=Path.Combine(AppContext.BaseDirectory,"PowerShell","MyLibrary.psd1");
        start.Environment["TestDatabase"]=paths.Database;
        start.Environment["TestSettings"]=paths.Settings;
        start.Environment["TestFolder"]=folder;
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-Command");
        start.ArgumentList.Add("""
            $ErrorActionPreference='Stop'
            [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
            $module=Import-Module $env:TestModule -PassThru
            & $module { $script:AppSettings=$env:TestSettings }
            $rules=@((New-MyLibraryRule Artist Alice),(New-MyLibraryRule Filnamn Wpf -Join OCH))
            $tracks=Find-MyLibraryTrack -Database $env:TestDatabase -Folder $env:TestFolder -Rule $rules
            ConvertTo-Json -Compress -InputObject @($tracks | ForEach-Object { $_.Sökväg })
            """);
        using var process=System.Diagnostics.Process.Start(start)!;
        var output=process.StandardOutput.ReadToEndAsync();
        var errors=process.StandardError.ReadToEndAsync();
        if(!process.WaitForExit(30000)){process.Kill(true);throw new TimeoutException("Find-MyLibraryTrack");}
        Check(process.ExitCode==0 && table.Rows.Count>0 && table.Rows.Cast<System.Data.DataRow>().Select(row=>(string)row["Sökväg"])
            .SequenceEqual(System.Text.Json.JsonSerializer.Deserialize<string[]>(output.Result)!),
            $"Kombinerad sökning ger samma filer i WPF och PowerShell på {language} {errors.Result}");
    }

    static void CheckShellProcess(AppPaths paths,string title="MyLibrary · Musikbibliotek",int exitCode=0)
    {
        var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(Path.GetDirectoryName(typeof(DesktopApplication).Assembly.Location)!,"MyLibrary.exe")) {
            UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true
        };
        start.ArgumentList.Add("--data-directory");start.ArgumentList.Add(paths.Directory);
        using var process=System.Diagnostics.Process.Start(start)!;
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        var output=process.StandardOutput.ReadToEndAsync();
        var errors=process.StandardError.ReadToEndAsync();
        bool passed=false;
        try
        {
            nint FindProcessWindow()
            {
                nint found=0;
                while((found=FindWindowEx(0,found,null,title))!=0)
                {
                    GetWindowThreadProcessId(found,out uint owner);
                    if(owner==process.Id && IsWindowVisible(found))return found;
                }
                return 0;
            }
            nint mainWindow=0;
            var deadline=Environment.TickCount64+30000;
            while(Environment.TickCount64<deadline && !process.HasExited)
            {
                mainWindow=FindProcessWindow();
                if(mainWindow!=0)break;
                Thread.Sleep(50);
            }
            Check(!process.HasExited && mainWindow!=0,$"Programmet startar med isolerad datamapp (titel: {title}, {elapsed.ElapsedMilliseconds} ms)");
            bool closing=PostMessage(mainWindow,0x10,0,0);
            deadline=Environment.TickCount64+30000;
            for(var retry=Environment.TickCount64+2000;!process.HasExited && Environment.TickCount64<deadline;Thread.Sleep(20))
            {
                // The workspace cancels closing while it writes; a user would close again.
                if(Environment.TickCount64>retry && IsWindowVisible(mainWindow)){PostMessage(mainWindow,0x10,0,0);retry=Environment.TickCount64+2000;}
            }
            Check(closing && process.HasExited && process.ExitCode==exitCode,
                "WPF-programmet stänger arbetsytan och värden utan kvarhängande process");
            passed=true;
        }
        finally
        {
            if(!process.HasExited){process.Kill(true);process.WaitForExit(5000);}
            if(!passed)
            {
                if(output.IsCompletedSuccessfully)Console.Error.WriteLine(output.Result);
                if(errors.IsCompletedSuccessfully)Console.Error.WriteLine(errors.Result);
            }
        }
    }
}
