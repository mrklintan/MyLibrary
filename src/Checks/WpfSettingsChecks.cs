using MyLibrary.App;
using MyLibrary.Shell;
using MyLibrary.Undo;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;

internal partial class Checks
{
    static void CheckLanguageResources()
    {
        // Avoid cached fallback results from normal UI lookups.
        var resources=new System.Resources.ResourceManager(UiText.Resources.BaseName,typeof(UiText).Assembly);
        Dictionary<string,string> Read(string code)
        {
            var culture=System.Globalization.CultureInfo.GetCultureInfo(code);
            var set=resources.GetResourceSet(culture,true,false)??throw new InvalidDataException($"Resurs saknas: {code}");
            return set.Cast<System.Collections.DictionaryEntry>().ToDictionary(e=>(string)e.Key,e=>(string)e.Value!);
        }
        static string[] Slots(string value)
        {
            System.Text.CompositeFormat.Parse(value);
            return System.Text.RegularExpressions.Regex.Matches(value,@"(?<!\{)\{(\d+)").Select(m=>m.Groups[1].Value).Order().ToArray();
        }
        var english=Read("");
        Check(english.Count>0 && english.Values.All(s=>!string.IsNullOrWhiteSpace(s)),"Engelska grundresurser har text");
        foreach(var choice in UiText.Languages){
            var translated=choice.Code=="en"?english:Read(choice.Code);
            Check(translated.Keys.ToHashSet().SetEquals(english.Keys),$"{choice.Name} har samma nycklar som engelska");
            foreach(var (key,value) in translated)
                Check(!string.IsNullOrWhiteSpace(value) && Slots(value).SequenceEqual(Slots(english[key])),
                    $"{choice.Name} har text och rätt formatplatser för {key}");
        }
        Check(resources.GetString("Settings",System.Globalization.CultureInfo.GetCultureInfo("it"))=="Settings",
            "Saknad språkresurs använder engelska");
    }

    // settings.json: migration from the old Dark flag, round trip of the new settings, log cleanup and the QuickPlay path.
    static void CheckSettingsFile(string temp)
    {
        CheckLanguageResources();
        string file=Path.Combine(temp,"old-settings.json");
        Check(Settings.Read(file).UiLanguage=="en","Ny installation startar på engelska");
        foreach(var code in new[]{"en","es","sv","xx",null}){
            File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new{UiLanguage=code,Text="Kvar"}));
            var selected=Settings.Read(file);
            selected.Save(file);
            var restored=Settings.Read(file);
            Check(restored.UiLanguage==(code is "es" or "sv"?code:"en") && restored.Text=="Kvar",
                $"Språkval '{code}' läses och sparas med engelska som reserv");
        }
        File.WriteAllText(file,"""{"Columns":[{"Name":"Titel","Width":160,"Position":0}],"Sort":"Titel","Rules":[{"Field":"Titel","Mode":"Innehåller","Value":"OCH","Join":"ELLER"}]}""");
        Settings.Read(file).Save(file);
        var legacy=Settings.Read(file);
        Check(legacy.Columns is [{Name:"Titel",Width:160}] && legacy.Sort=="Titel" &&
            legacy.Rules is [{Field:"Titel",Mode:"Innehåller",Value:"OCH",Join:"ELLER"}],
            "Äldre kolumnval, sortering, sökord och regelnycklar bevaras vid omsparning");
        foreach(var dark in new[]{true,false}){
            File.WriteAllText(file,$$"""{"Dark":{{(dark?"true":"false")}},"Text":"Kvar","FutureSetting":"behåll"}""");
            var old=Settings.Load(file);
            Check(old.Theme==(dark?ThemeMode.Dark:ThemeMode.Light) && old.Dark==dark && old.SchemaVersion>=1 && old.Text=="Kvar" &&
                old.UiLanguage=="en" && old.Accent=="" && old.LogRetentionDays==30 && old.QuickPlayPath=="",
                $"En äldre fil med Dark={dark} blir temat {(dark?"Mörkt":"Ljust")} med standardvärden för nya inställningar");
            old.Save(file);
            Check(System.Text.Json.JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("FutureSetting").GetString()=="behåll","Okända fält i en äldre fil bevaras vid sparning");
        }
        var current=Settings.Load(file);
        current.Theme=ThemeMode.System;current.Dark=true;current.Accent="#107C10";current.LogRetentionDays=7;current.QuickPlayPath=@"C:\Spelare\QuickPlay.exe";
        current.BackgroundScan=false;current.Recursive=false;
        current.Save(file);
        var back=Settings.Load(file);
        Check(back.Theme==ThemeMode.System && back.Accent=="#107C10" && back.LogRetentionDays==7 && back.QuickPlayPath==@"C:\Spelare\QuickPlay.exe" &&
            !back.BackgroundScan && !back.Recursive && back.Dark,
            "Tema, accentfärg, loggrensning, QuickPlay, bakgrundsskanning och undermappar sparas och läses tillbaka");

        var logs=Directory.CreateDirectory(Path.Combine(temp,"cleanup",IssueLog.FolderName)).FullName;
        var now=new DateTime(2026,5,1,12,0,0);
        string oldLog=Path.Combine(logs,"gammal.txt"),newLog=Path.Combine(logs,"ny.txt"),other=Path.Combine(logs,"annat.dat");
        foreach(var (path,age) in new[]{(oldLog,31),(newLog,29),(other,90)}){File.WriteAllText(path,"x");File.SetLastWriteTime(path,now.AddDays(-age));}
        int removed=IssueLog.Cleanup(Path.GetDirectoryName(logs)!,30,now);
        Check(removed==1 && !File.Exists(oldLog) && File.Exists(newLog) && File.Exists(other),"Felloggar äldre än gränsen rensas, nyare loggar och andra filer behålls");
        Check(IssueLog.Cleanup(Path.Combine(temp,"saknas"),30,now)==0,"Rensning av en datamapp utan Loggar gör ingenting");

        Check(LibraryWorkspace.QuickPlayExe("")==Path.Combine(AppContext.BaseDirectory,"QuickPlay","QuickPlay.WinUI.exe") &&
            LibraryWorkspace.QuickPlayExe(@" D:\QuickPlay\Spela.exe ")==@"D:\QuickPlay\Spela.exe",
            "QuickPlay använder programmet bredvid MyLibrary när fältet är tomt och annars den angivna sökvägen");
    }

    static void CheckHistoryButtons(SW.Window window,ShellViewModel model)
    {
        var button=(Wpf.Ui.Controls.Button)window.FindName("UndoButton");
        var arrow=(Wpf.Ui.Controls.Button)window.FindName("HistoryArrow");
        Check(!model.HasHistory && !button.IsEnabled && !arrow.IsEnabled && button.Opacity<1 && arrow.Opacity<1,
            "Utan historik är båda delarna dimmade");
        // Exercise the state where both directions are available without changing any files.
        model.CanUndo=model.CanRedo=true;
        try{
            arrow.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            PumpShell(()=>arrow.ContextMenu.IsLoaded);
            Check(button.IsEnabled && arrow.IsEnabled && arrow.ContextMenu.Items.OfType<SW.Controls.MenuItem>().All(i=>i.IsEnabled),
                "Båda historikkommandona kan vara aktiva samtidigt");
        }
        finally{
            CloseMenu(arrow.ContextMenu);
            model.CanUndo=model.CanRedo=false;
        }
    }

    // Följ Windows follows the system setting, and a fixed accent reaches WPF-UI's accent resources.
    static void CheckThemeModes(SW.Window window,IThemeService theme,ISettingsService settings)
    {
        theme.Apply(ThemeMode.System,"");
        Check(theme.Mode==ThemeMode.System && theme.IsDark==ThemeService.SystemDark() && settings.Current.Dark==theme.IsDark,
            "Följ Windows ger samma tema som Windows appinställning");
        theme.Apply(ThemeMode.Dark,"#107C10");
        Check(theme.IsDark && settings.Current.Accent=="#107C10" &&
            window.TryFindResource("SystemAccentColor") is SW.Media.Color {R:0x10,G:0x7C,B:0x10},
            "En fast accentfärg används av WPF-UI");
        theme.Apply(ThemeMode.Dark,"");
        Check(settings.Current.Accent=="" && settings.Current.Theme==ThemeMode.Dark,"Windows accentfärg är standard igen");
        theme.Apply(ThemeMode.Dark,"inte-en-färg");
        Check(settings.Current.Accent=="","En okänd accentfärg ger Windows accentfärg i stället för ett fel");
    }

    // Radera in the main list asks first and is undone from Ctrl+Z, the title-bar button and the history window, where single
    // files can be redone or undone and a step removed. The posted keys carry no Ctrl state, so the window's key bindings run directly.
    // The accent pill WPF-UI draws on a selected list item or table row, or null when it is hidden.
    static SW.Media.Color? SelectionPill(SW.Controls.Control? item)=>
        item?.Template?.FindName("ActiveRectangle",item) is SW.Shapes.Shape {IsVisible:true,Fill:SW.Media.SolidColorBrush fill}?fill.Color:null;
    // A selected table row's fill must be the library tree's selection fill.
    static bool TreeFill(SW.Controls.Control? row)=>
        row?.Template?.FindName("DGR_Border",row) is SW.Controls.Border {Background:SW.Media.SolidColorBrush fill} &&
        row.TryFindResource("TreeViewItemBackgroundSelected") is SW.Media.SolidColorBrush tree && fill.Color==tree.Color;
    static void CheckUndoShell(SW.Window window,LibraryWorkspace workspace,ShellViewModel model,IThemeService theme)
    {
        var list=workspace.List;
        var row=list.Rows.First();
        string file=(string)row["Sökväg"];
        list.SetCurrent(row,"Titel",true);
        var button=(Wpf.Ui.Controls.Button)window.FindName("UndoButton");
        var arrow=(Wpf.Ui.Controls.Button)window.FindName("HistoryArrow");
        var undoMenu=arrow.ContextMenu!;
        var undo=(SW.Controls.MenuItem)undoMenu.Items[0];
        var redo=(SW.Controls.MenuItem)undoMenu.Items[1];
        void OpenMenu(){
            arrow.RaiseEvent(new SW.RoutedEventArgs(SW.Controls.Primitives.ButtonBase.ClickEvent));
            PumpShell(()=>undoMenu.IsOpen && undoMenu.IsLoaded);
        }
        var confirm=Answer("Radera",6);
        WpfKey(list.List,SW.Input.Key.Delete);
        PumpShell(()=>!File.Exists(file) && model.CanUndo);
        Check(confirm.IsCompleted && !File.Exists(file) && workspace.History.Next(false)?.Kind==UndoItem.RecycleKind,
            "Delete i listan frågar och flyttar filen till papperskorgen som ett steg i historiken");

        Check(SW.Automation.AutomationProperties.GetName(button)=="Ångra" && button.IsEnabled &&
            Equals(button.ToolTip,model.UndoLabel) && model.UndoLabel.StartsWith("Ångra: ") && model.UndoLabel.EndsWith("(Ctrl+Z)"),
            "Ångra-knappen i titelraden har skärmläsarnamn och visar nästa steg i verktygstipset");
        System.Windows.Input.ICommand Binding(SW.Input.Key key)=>window.InputBindings.OfType<SW.Input.KeyBinding>()
            .Single(b=>b.Key==key && b.Modifiers==SW.Input.ModifierKeys.Control).Command;
        OpenMenu();
        Check(undoMenu.Items.Count==2 && undo.IsEnabled && !redo.IsEnabled && redo.Opacity<1 &&
            Equals(undo.Header,model.UndoLabel) && ReferenceEquals(button.Command,undo.Command) &&
            ReferenceEquals(undo.Command,Binding(SW.Input.Key.Z)) && ReferenceEquals(redo.Command,Binding(SW.Input.Key.Y)),
            "Meny, huvudknapp och genvägar använder samma historikkommandon");
        CloseMenu(undoMenu);
        Binding(SW.Input.Key.Z).Execute(null);
        PumpShell(()=>File.Exists(file) && !button.IsEnabled && arrow.IsEnabled);
        Check(File.Exists(file) && model.CanRedo && !model.CanUndo && button.Opacity<1 && arrow.Opacity==1 &&
            model.RedoLabel.StartsWith("Gör om: "),"Ctrl+Z återställer filen och lämnar bara pilen aktiv");
        OpenMenu();
        Check(!undo.IsEnabled && undo.Opacity<1 && redo.IsEnabled && redo.Opacity==1 && Equals(redo.Header,model.RedoLabel),
            "Menyn visar nästa Gör om och dimmar Ångra");
        CloseMenu(undoMenu);
        redo.Command.Execute(null);
        PumpShell(()=>!File.Exists(file) && button.IsEnabled);
        Check(!File.Exists(file) && model.CanUndo && button.Opacity==1,"Gör om från menyn aktiverar Ångra");
        ((SW.Automation.Provider.IInvokeProvider)new SW.Automation.Peers.ButtonAutomationPeer(button)).Invoke();
        PumpShell(()=>File.Exists(file));
        Check(File.Exists(file),"Ett klick på Ångra-knappen ångrar");
        Binding(SW.Input.Key.Y).Execute(null);
        PumpShell(()=>!File.Exists(file));
        Check(!File.Exists(file) && model.CanUndo,"Ctrl+Y gör om raderingen");
        OpenMenu();
        Check(undoMenu.IsOpen && !File.Exists(file),"Pilen öppnar menyn utan att ångra");
        CloseMenu(undoMenu);
        undo.Command.Execute(null);
        PumpShell(()=>File.Exists(file));

        // Menus show the library tree's accent line on the highlighted item only.
        PumpShell(()=>list.Rows.Any(r=>Equals(r["Sökväg"],file)));
        Invoke(workspace,"AddFileItems",list.Rows.First(r=>Equals(r["Sökväg"],file)),"Titel");
        var menu=list.List.ContextMenu!;
        menu.PlacementTarget=list.List;menu.IsOpen=true;
        PumpShell(()=>menu.IsLoaded);
        var item=menu.Items.OfType<SW.Controls.MenuItem>().First(i=>i.IsEnabled);
        int Pills()=>SW.Documents.AdornerLayer.GetAdornerLayer(item)?.GetAdorners(item)?.Length??0;
        var highlighted=typeof(SW.Controls.MenuItem).GetProperty("IsHighlighted")!;
        highlighted.SetValue(item,true);
        int shown=Pills();
        highlighted.SetValue(item,false);
        Check(shown==1 && Pills()==0 && MyLibrary.Shell.Theme.MenuAccent.GetShown(item)==false,"Menyraden visar accentlinjen bara när den är markerad");
        menu.IsOpen=false;

        workspace.ShowHistory();
        PumpShell(()=>WpfDialog("Ångerhistorik")!=null);
        var history=WpfDialog("Ångerhistorik")!;
        var steps=WpfControl<SW.Controls.DataGrid>(history,"Steg");
        Check(steps.HeadersVisibility==SW.Controls.DataGridHeadersVisibility.All && list.List.HeadersVisibility==SW.Controls.DataGridHeadersVisibility.All,
            "Dialogens tabeller har samma radhuvud med markeringslinje som huvudlistan");
        Check(steps.SelectedItem is UndoStep {Kind:UndoItem.RecycleKind,Status:"Ångrad"},"Historiken visar raderingen som ångrad");
        SW.Media.Color? Tree()=>(history.TryFindResource("TreeViewItemSelectionIndicatorForeground") as SW.Media.SolidColorBrush)?.Color;
        var before=Tree();
        Check(SelectionPill(steps.ItemContainerGenerator.ContainerFromIndex(0) as SW.Controls.Control)==before && before!=null,
            "Den markerade raden i historiken har bibliotekets accentlinje");
        string accent=theme.Accent;
        theme.Apply(theme.Mode,"#107C10");
        PumpShell(()=>Tree()!=before);
        Check(SelectionPill(steps.ItemContainerGenerator.ContainerFromIndex(0) as SW.Controls.Control)==Tree() && Tree()!=before,
            "Tabellens accentlinje följer bytt accentfärg som bibliotekets träd");
        theme.Apply(theme.Mode,accent);
        foreach(var mode in new[]{ThemeMode.Dark,ThemeMode.Light})
        {
            theme.Apply(mode,theme.Accent);
            PumpShell(()=>theme.IsDark==(mode==ThemeMode.Dark));
            string name=mode==ThemeMode.Dark?"dark":"light";
            CaptureDialog(history,$"history-{name}");
            CaptureShell(window,$"undo-shell-{name}");
        }
        var again=Answer("Gör om",6);
        WpfClick(history,"Gör om steget");
        PumpShell(()=>!File.Exists(file));
        Check(again.IsCompleted && !File.Exists(file),"Historiken gör om ett steg efter bekräftelse");
        ((System.Collections.IEnumerable)WpfControl<SW.Controls.DataGrid>(history,"Filer i steget").ItemsSource).Cast<HistoryWindow.FileRow>().Single().Selected=true;
        var partial=Answer("Ångra",6);
        WpfClick(history,"Ångra steget");
        PumpShell(()=>File.Exists(file));
        Check(partial.IsCompleted && File.Exists(file),"Historiken ångrar markerade filer");
        int count=workspace.History.Steps().Count;
        var removed=Answer("Ta bort ur historiken",6);
        WpfClick(history,"Ta bort ur historiken");
        PumpShell(()=>workspace.History.Steps().Count==count-1);
        Check(removed.IsCompleted && workspace.History.Steps().Count==count-1 && File.Exists(file),"Ta bort ur historiken tar bort steget men inte filen");
        var close=WpfControl<Wpf.Ui.Controls.Button>(history,"Stäng");
        Check(close.Appearance==Wpf.Ui.Controls.ControlAppearance.Primary,"Stäng i historiken har accentfärg");
        WpfClick(history,"Stäng");
        PumpShell(()=>WpfDialog("Ångerhistorik")==null);
        Check(WpfDialog("Ångerhistorik")==null,"Stäng stänger historiken");
        PumpShell(()=>list.Rows.Any(r=>Equals(r["Sökväg"],file)));
    }
    // Inställningar from Visa: categories, keyboard, screen reader names, column and layout reset, and a theme change that is saved at once.
    static void CheckSettingsWindow(SW.Window dialog,IThemeService theme,AppPaths paths,LibraryWorkspace workspace,DockingService docking)
    {
        var window=(SettingsWindow)dialog;
        var list=window.Categories;
        var names=list.Items.Cast<SettingsCategory>().Select(c=>c.Name).ToArray();
        Check(names.SequenceEqual(["Utseende","Kolumner","Skanning","Filer och mappar","Ångra","Kortkommandon"]) &&
            SW.Automation.AutomationProperties.GetName(list)=="Kategorier" &&
            Enumerable.Range(0,names.Length).All(i=>list.ItemContainerGenerator.ContainerFromIndex(i) is SW.DependencyObject item &&
                SW.Automation.AutomationProperties.GetName(item)==names[i]),
            "Inställningar visar kategorierna med skärmläsarnamn");
        PumpShell(()=>SW.Input.Keyboard.FocusedElement is SW.Controls.ListViewItem);
        Check(list.SelectedIndex==0 && ReferenceEquals(SW.Input.Keyboard.FocusedElement,list.ItemContainerGenerator.ContainerFromIndex(0)),
            "Fokus startar på den valda kategorin");
        bool Shows(string name)=>Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text==name && t.FontSize==20 && t.IsVisible);
        PressKeys(dialog,()=>{},0x28); // Down
        PumpShell(()=>Shows("Kolumner"));
        Check(list.SelectedIndex==1 && Shows("Kolumner"),"Pil ned byter kategori och visar dess inställningar");
        string Mode()=>theme.IsDark?"dark":"light";
        void CaptureAll(){
            CaptureDialog(dialog,$"settings-focus-{Mode()}");
            foreach(var (index,slug) in new[]{(0,"appearance"),(1,"columns"),(2,"scan"),(3,"files"),(4,"undo")}){
                list.SelectedIndex=index;PumpShell(()=>Shows(names[index]));
                CaptureDialog(dialog,$"settings-{slug}-{Mode()}");
            }
            list.SelectedIndex=0;PumpShell(()=>Shows("Utseende"));
            var appearance=(AppearanceSettings)list.Items[0];
            var closeButton=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Stäng");
            static bool Red(SW.Controls.Control c)=>c.Background is SW.Media.SolidColorBrush b && b.Color.R>b.Color.G+0x30;
            appearance.Accent="#C42B1C";
            PumpShell(()=>Red(closeButton));
            Check(Red(closeButton),$"En fast accentfärg ger Stäng-knappen accentfärgen ({Mode()})");
            CaptureDialog(dialog,$"settings-accent-{Mode()}");
            appearance.Accent="";
        }
        CaptureAll();

        list.SelectedIndex=1;PumpShell(()=>Shows("Kolumner"));
        var grid=workspace.List.List;
        var moved=grid.Columns.First(c=>workspace.Columns.Single(w=>w.Name==MyLibrary.Shell.Tracks.LibraryList.Name(c)).CanToggle);
        string movedName=MyLibrary.Shell.Tracks.LibraryList.Name(moved);
        moved.Width=333;moved.DisplayIndex=grid.Columns.Count-1;
        workspace.SetColumnVisible(movedName,false);
        WpfClick(dialog,"Återställ kolumner");
        PumpShell(()=>moved.Visibility==SW.Visibility.Visible);
        Check(moved.Visibility==SW.Visibility.Visible && moved.Width.Value!=333 && moved.DisplayIndex!=grid.Columns.Count-1 &&
            workspace.Columns.All(c=>c.Visible),
            "Återställ kolumner återställer bredd, ordning och synlighet");

        list.SelectedIndex=3;PumpShell(()=>Shows("Filer och mappar"));
        var files=(FileSettings)list.Items[3];
        bool Warns()=>Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text=="Filen finns inte." && t.IsVisible);
        files.QuickPlayPath=Path.Combine(paths.Directory,"saknas","QuickPlay.exe");
        PumpShell(Warns);
        bool ShowsDefault()=>Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text==files.DefaultQuickPlay &&
            t.TextWrapping==SW.TextWrapping.Wrap && t.IsVisible);
        bool warned=Warns() && !ShowsDefault() && Settings.Load(paths.Settings).QuickPlayPath==files.QuickPlayPath;
        CaptureDialog(dialog,$"settings-quickplay-{(theme.IsDark?"dark":"light")}");
        files.QuickPlayPath="";
        PumpShell(()=>!Warns() && ShowsDefault());
        Check(ShowsDefault(),"Ett tomt QuickPlay-fält visar hela standardsökvägen med radbrytning");
        Check(warned && !Warns(),"En QuickPlay-sökväg som saknas sparas men visar Filen finns inte, och ett tomt fält visar ingen varning");

        list.SelectedIndex=4;PumpShell(()=>Shows("Ångra"));
        var undo=(UndoSettings)list.Items[4];
        undo.ConfirmDelete=false;undo.Days=14;undo.Megabytes=50;
        var saved=Settings.Load(paths.Settings);
        Check(!saved.ConfirmDelete && saved.UndoDays==14 && saved.UndoMegabytes==50 && undo.Location==Path.GetDirectoryName(workspace.History.File) &&
            Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text.EndsWith(" MB") && t.Text.Contains("steg")),
            "Ångra sparar Bekräfta radering och historikens gränser direkt och visar plats och storlek");
        undo.ConfirmDelete=true;

        list.SelectedIndex=5;PumpShell(()=>Shows("Kortkommandon"));
        var listen=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Lyssna");
        WpfClick(dialog,"Lyssna");
        WpfKey(listen,SW.Input.Key.F2);
        Check(Logical(dialog).OfType<SW.Controls.TextBlock>().Any(t=>t.Text.Contains("används redan för Redigera")),
            "En upptagen tangent visar vilket kommando som använder den");
        WpfKey(listen,SW.Input.Key.F8);
        Check(Settings.Load(paths.Settings).ListShortcuts["Listen"]=="F8" && Equals(listen.Content,"F8"),"Ny genväg sparas direkt");
        WpfClick(dialog,"Lyssna");WpfKey(listen,SW.Input.Key.Back);
        Check(Settings.Load(paths.Settings).ListShortcuts["Listen"]=="","Backsteg tar bort genvägen");
        WpfClick(dialog,"Återställ kortkommandon");
        Check(Settings.Load(paths.Settings).ListShortcuts.Count==0 && Equals(listen.Content,"Mellanslag"),"Återställ tar tillbaka Mellanslag");

        list.SelectedIndex=0;PumpShell(()=>Shows("Utseende"));
        var language=WpfControl<SW.Controls.ComboBox>(dialog,"Språk");
        var ribbon=(Fluent.Ribbon)SW.Application.Current.MainWindow.FindName("Commands");
        var dataCulture=System.Globalization.CultureInfo.CurrentCulture;
        Check(language.Items.Cast<LanguageChoice>().Select(item=>item.Name).SequenceEqual(["English","Español","Svenska"]) &&
            Equals(language.SelectedValue,"sv"),"Språklistan visar egna språknamn och startvärdet");
        foreach(var (code,title,heading,label,tab) in new[]{
            ("en","Settings","Appearance","Language","View"),
            ("es","Configuración","Apariencia","Idioma","Ver"),
            ("sv","Inställningar","Utseende","Språk","Visa")}){
            language.SelectedValue=code;
            PumpShell(()=>window.Title==title && Shows(heading) && Equals(ribbon.Tabs[2].Header,tab));
            var preview=MyLibrary.Search.Engine.Preview([new("Titel","Innehåller","OCH","OCH"),new("Titel","Innehåller","x","INTE")],UiLabels.Label);
            Check(preview.Contains(code switch {"en"=>"'OCH' And Not ([Title] Contains","es"=>"'OCH' Y No ([Título] Contiene",_=>"'OCH' Och Inte ([Titel] Innehåller"}) &&
                UiLabels.Label("ELLER")== (code switch {"en"=>"Or","es"=>"O",_=>"Eller"}),"Sökoperatorer översätts utan att ändra söktexten");

            language=WpfControl<SW.Controls.ComboBox>(dialog,label);
            dialog.UpdateLayout();
            var panel=(SW.Controls.StackPanel)language.Parent;
            var caption=panel.Children.OfType<SW.Controls.TextBlock>().Single(t=>t.Text==label);
            var reset=WpfControl<Wpf.Ui.Controls.Button>(dialog,UiText.Current["ResetWindowLayout"]);
            foreach(var element in new SW.FrameworkElement[]{caption,language,reset}){
                var origin=element.TranslatePoint(new SW.Point(),panel);
                element.Measure(new SW.Size(double.PositiveInfinity,double.PositiveInfinity));
                Check(element.IsVisible && element.ActualHeight>0 && origin.X>=-1 && origin.X+element.ActualWidth<=panel.ActualWidth+1 &&
                    element.DesiredSize.Width-element.Margin.Left-element.Margin.Right<=element.ActualWidth+1 &&
                    element.DesiredSize.Height-element.Margin.Top-element.Margin.Bottom<=element.ActualHeight+1,
                    $"Inställningar på {code} rymmer {element}");
            }
            Check(UiLabels.Diagnostic("Ogiltigt värde för Titel.")==(code switch {
                    "en"=>"Invalid value for Title.","es"=>"Valor no válido para Título.",_=>"Ogiltigt värde för Titel."}) &&
                UiLabels.Diagnostic("No track is loaded.")==UiText.Current["NoTrackIsLoaded"] &&
                UiLabels.Diagnostic("Filen finns inte längre.")==UiText.Current["TheFileNoLongerExists"] &&
                UiLabels.TemplateMessage("Namnet fanns redan och fick tillägget (17).")==UiText.Format("IssueSuffix",17) &&
                UiLabels.TemplateMessage("Titel, År saknas för undermappen.")==UiText.Format("IssueMissingFolderFields",UiLabels.Label("Titel")+", "+UiLabels.Label("År")) &&
                UiLabels.Diagnostic(@"Filen finns inte i indexet: C:\Titel\År.mp3")==UiText.Format("IssueMissingTrack",@"C:\Titel\År.mp3") &&
                UiLabels.Diagnostic("ID3: Titel")=="ID3: Titel",$"Core- och mallfel på {code} bevarar sökvägar, nummer och tekniska fel");
            var moment=new DateTime(2026,12,10,16,29,0,DateTimeKind.Local);
            var expected=System.Globalization.CultureInfo.GetCultureInfo(code switch {"sv"=>"sv-SE","es"=>"es-ES",_=>"en-US"});
            Check(MyLibrary.Shell.Tracks.MediaColumns.Format("Ändrad",moment.ToUniversalTime().Ticks)==moment.ToString("g",expected),
                $"Lokalt datum visas på {code} utan dubbel tidsomvandling");
            Check(Equals(workspace.List.Column("Titel")?.Header,code switch {"en"=>"Title","es"=>"Título",_=>"Titel"}) &&
                Equals(language.SelectedValue,code),"Kolumnrubrik och språklista följer språket med oförändrad kolumnnyckel");
            Check(SW.Automation.AutomationProperties.GetName(language)==label &&
                Settings.Read(paths.Settings).UiLanguage==code && System.Globalization.CultureInfo.CurrentCulture.Equals(dataCulture) &&
                WpfControl<Wpf.Ui.Controls.TitleBar>(dialog).Title==title && ((SettingsCategory)list.Items[0]).Name==heading,
                $"Språkbyte till {code} uppdaterar öppna vyer och sparas utan ändrat dataformat");
        }
        docking.Folder!.ToggleAutoHide();
        PumpShell(()=>docking.Folder!.IsAutoHidden);
        WpfClick(dialog,"Återställ fönsterlayout");
        PumpShell(()=>!docking.Folder!.IsAutoHidden);
        Check(!docking.Folder!.IsAutoHidden && !docking.Folder.IsFloating && docking.Player!.IsVisible && docking.Folder.Content is FolderPane,
            "Återställ fönsterlayout dockar mappanelen och spelaren som från början");

        WpfControl<SW.Controls.RadioButton>(dialog,"Ljust").IsChecked=true;
        PumpShell(()=>!theme.IsDark);
        Check(!theme.IsDark && Settings.Load(paths.Settings).Theme==ThemeMode.Light,"Ett temaval i Inställningar gäller och sparas direkt");
        list.SelectedIndex=1;PumpShell(()=>Shows("Kolumner"));
        ((SW.UIElement)list.ItemContainerGenerator.ContainerFromIndex(1)).Focus();
        CaptureAll();
        var close=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Stäng");
        Check(close.IsCancel && !Logical(dialog).OfType<Wpf.Ui.Controls.Button>().Any(b=>SW.Automation.AutomationProperties.GetName(b) is "OK" or "Avbryt" or "Spara"),
            "Inställningar har bara en Stäng-knapp och ingen OK eller Avbryt");
        WpfClick(dialog,"Stäng");
    }

    // The themed message dialog keeps the MessageBox buttons, default button and results.
    static void CheckMessageDialog(SW.Window owner,bool dark)
    {
        var handle=new SW.Interop.WindowInteropHelper(owner).Handle;
        SW.MessageBoxResult Ask(SW.MessageBoxButton buttons,SW.MessageBoxResult preferred,Action<SW.Window> step)
        {
            var answer=OnWpfDialog("Testfråga",step);
            var result=MessageDialog.Show(handle,dark,"Vill du fortsätta?","Testfråga",buttons,SW.MessageBoxImage.Question,preferred);
            answer();
            return result;
        }
        bool defaultNo=false;
        var yes=Ask(SW.MessageBoxButton.YesNo,SW.MessageBoxResult.No,dialog=>{
            defaultNo=WpfControl<Wpf.Ui.Controls.Button>(dialog,"Nej").IsDefault && !WpfControl<Wpf.Ui.Controls.Button>(dialog,"Ja").IsDefault;
            CaptureDialog(dialog,$"message-{(dark?"dark":"light")}");
            WpfClick(dialog,"Ja");
        });
        Check(yes==SW.MessageBoxResult.Yes && defaultNo,"Meddelanderutan har begärd standardknapp och Ja ger Yes");
        var escape=Ask(SW.MessageBoxButton.YesNo,SW.MessageBoxResult.None,dialog=>PressKeys(dialog,()=>{},0x1B));
        Check(escape==SW.MessageBoxResult.No,"Esc i en Ja/Nej-fråga ger Nej");
        var cancel=Ask(SW.MessageBoxButton.YesNoCancel,SW.MessageBoxResult.None,dialog=>PressKeys(dialog,()=>{},0x1B));
        var ok=Ask(SW.MessageBoxButton.OK,SW.MessageBoxResult.None,dialog=>WpfClick(dialog,"OK"));
        Check(cancel==SW.MessageBoxResult.Cancel && ok==SW.MessageBoxResult.OK,"Esc ger Avbryt när den finns och OK ger OK");
    }
}
