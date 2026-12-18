using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using MyLibrary.App;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using WData = System.Windows.Data;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Settings;

// A category in Inställningar: its ViewModel and the view that binds to it. Register new ones in AddSettingsWindow.
internal abstract partial class SettingsCategory(ISettingsService settings) : ObservableObject
{
    protected ISettingsService Settings { get; }=settings;
    public abstract string Name { get; }
    internal void RefreshName()=>OnPropertyChanged(nameof(Name));
    public abstract Ui.SymbolRegular Icon { get; }
    [ObservableProperty] string error="";
    internal abstract SW.FrameworkElement CreateView();
    public override string ToString()=>Name;

    // Applies a change and saves settings.json; a failure is shown in the category instead of closing the window.
    protected void Change(Action change)
    {
        try { change();Settings.Save();Error=""; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Error=string.Format(UiText.Current["SaveError"],ex.Message);
        }
    }

    protected static Controls.TextBlock Label(string text)=>DialogFrame.Caption(text);
    protected static Ui.Button Action(string text,IRelayCommand command)
    {
        var button=DialogFrame.Secondary(text);
        button.Command=command;button.HorizontalAlignment=SW.HorizontalAlignment.Left;button.Margin=new SW.Thickness(0,16,0,0);
        return button;
    }
    protected static Controls.CheckBox Check(string text,string path)
    {
        var check=new Controls.CheckBox{Content=text,Margin=new SW.Thickness(0,4,0,4)};
        check.SetBinding(Controls.Primitives.ToggleButton.IsCheckedProperty,new WData.Binding(path){Mode=WData.BindingMode.TwoWay});
        return check;
    }
    protected static Ui.Button DialogButton(string text,string name,IRelayCommand command)
    {
        var button=DialogFrame.Secondary(text);
        button.Command=command;button.Margin=new SW.Thickness(8,0,0,0);
        SW.Automation.AutomationProperties.SetName(button,name);
        return button;
    }
    // A read-only path, or a bound one when path names a property, with buttons to its right.
    protected static Controls.DockPanel PathRow(string path,string name,bool bound,params Ui.Button[] buttons)
    {
        var text=new Ui.TextBox{IsReadOnly=true};
        if(bound){
            text.SetBinding(Controls.TextBox.TextProperty,new WData.Binding(path){Mode=WData.BindingMode.OneWay});
            text.SetBinding(SW.FrameworkElement.ToolTipProperty,new WData.Binding(path));
        }
        else{text.Text=path;text.ToolTip=path;}
        SW.Automation.AutomationProperties.SetName(text,name);
        return Row(text,buttons);
    }
    protected static Controls.DockPanel Row(SW.UIElement field,params Ui.Button[] buttons)
    {
        var row=new Controls.DockPanel();
        foreach(var button in buttons.Reverse()){Controls.DockPanel.SetDock(button,Controls.Dock.Right);row.Children.Add(button);}
        row.Children.Add(field);
        return row;
    }
    protected static Ui.NumberBox Number(string path,string name,double maximum,double largeChange)
    {
        var box=new Ui.NumberBox{Minimum=1,Maximum=maximum,SmallChange=1,LargeChange=largeChange,MaxDecimalPlaces=0,Width=160,HorizontalAlignment=SW.HorizontalAlignment.Left};
        SW.Automation.AutomationProperties.SetName(box,name);
        box.SetBinding(Ui.NumberBox.ValueProperty,new WData.Binding(path){Mode=WData.BindingMode.TwoWay});
        return box;
    }
}

internal sealed partial class AppearanceSettings(ISettingsService settings,IThemeService theme,IDockingService docking) : SettingsCategory(settings)
{
    public override string Name=>UiText.Current["Appearance"];
    public string Language
    {
        get=>Settings.Current.UiLanguage;
        set
        {
            if(value==Language)return;
            Change(()=>{
                Settings.Current.UiLanguage=value;
                UiText.Current.Apply(Settings.Current.UiLanguage);
            });
            OnPropertyChanged();

        }
    }
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.PaintBrush24;
    public static IReadOnlyList<(ThemeMode Mode,string Name)> Themes=>[(ThemeMode.Light,UiText.Current["Light"]),(ThemeMode.Dark,UiText.Current["Dark"]),(ThemeMode.System,UiText.Current["UseWindowsTheme"])];
    public IReadOnlyList<AccentChoice> Accents=>ThemeService.Accents;
    public ThemeMode Theme { get=>theme.Mode; set { if(value!=theme.Mode)Change(()=>theme.Apply(value,theme.Accent));OnPropertyChanged(); } }
    public string Accent { get=>theme.Accent; set { if(value!=theme.Accent)Change(()=>theme.Apply(theme.Mode,value));OnPropertyChanged(); } }
    [RelayCommand] void ResetLayout()=>Change(docking.ResetLayout);

    internal override SW.FrameworkElement CreateView()
    {
        var caption=Label("");
        caption.SetBinding(Controls.TextBlock.TextProperty,UiText.Bind("Language"));
        var language=new Controls.ComboBox{ItemsSource=UiText.Languages,DisplayMemberPath=nameof(LanguageChoice.Name),
            SelectedValuePath=nameof(LanguageChoice.Code),MinWidth=220,HorizontalAlignment=SW.HorizontalAlignment.Left};
        language.SetBinding(SW.Automation.AutomationProperties.NameProperty,UiText.Bind("Language"));
        language.SetBinding(Controls.Primitives.Selector.SelectedValueProperty,new WData.Binding(nameof(Language)){Mode=WData.BindingMode.TwoWay});
        var view=new Controls.StackPanel{Children={caption,language,Label(UiText.Current["Theme"])}};
        foreach(var (mode,name) in Themes){
            var radio=new Controls.RadioButton{Content=name,GroupName=UiText.Current["Theme"],IsChecked=Theme==mode,Margin=new SW.Thickness(0,4,0,4)};
            radio.Checked+=(_,_)=>Theme=mode;
            view.Children.Add(radio);
        }
        view.Children.Add(Label(UiText.Current["AccentColor"]));
        var accent=new Controls.ComboBox{ItemsSource=Accents,ItemTemplate=AccentTemplate(),SelectedValuePath=nameof(AccentChoice.Value),
            MinWidth=220,HorizontalAlignment=SW.HorizontalAlignment.Left};
        Controls.TextSearch.SetTextPath(accent,nameof(AccentChoice.Name));
        SW.Automation.AutomationProperties.SetName(accent,UiText.Current["AccentColor"]);
        accent.SetBinding(Controls.Primitives.Selector.SelectedValueProperty,new WData.Binding(nameof(Accent)){Mode=WData.BindingMode.TwoWay});
        view.Children.Add(accent);
        view.Children.Add(Action(UiText.Current["ResetWindowLayout"],ResetLayoutCommand));
        return view;
    }

    // A colour swatch before each accent's name.
    static SW.DataTemplate AccentTemplate()
    {
        var row=new SW.FrameworkElementFactory(typeof(Controls.StackPanel));
        row.SetValue(Controls.StackPanel.OrientationProperty,Controls.Orientation.Horizontal);
        var swatch=new SW.FrameworkElementFactory(typeof(Controls.Border));
        swatch.SetValue(SW.FrameworkElement.WidthProperty,14.0);swatch.SetValue(SW.FrameworkElement.HeightProperty,14.0);
        swatch.SetValue(Controls.Border.CornerRadiusProperty,new SW.CornerRadius(3));
        swatch.SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(0,0,8,0));
        swatch.SetBinding(Controls.Border.BackgroundProperty,new WData.Binding(nameof(AccentChoice.Swatch)));
        var text=new SW.FrameworkElementFactory(typeof(Controls.TextBlock));
        text.SetBinding(Controls.TextBlock.TextProperty,new WData.Binding(nameof(AccentChoice.Name)));
        row.AppendChild(swatch);row.AppendChild(text);
        return new SW.DataTemplate{VisualTree=row};
    }
}

// The same column choices as the ribbon's Kolumner menu, read from ShellViewModel.Columns.
internal sealed partial class ColumnSettings(ISettingsService settings,ShellViewModel shell,IWorkspace workspace) : SettingsCategory(settings)
{
    public override string Name=>UiText.Current["Columns"];
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.ColumnTriple24;
    public ShellViewModel Shell=>shell;
    [RelayCommand] void ResetColumns()=>Change(workspace.ResetColumns);

    internal override SW.FrameworkElement CreateView()
    {
        var columns=new Controls.ItemsControl{Focusable=false};
        var check=new SW.FrameworkElementFactory(typeof(Controls.CheckBox));
        check.SetBinding(Controls.ContentControl.ContentProperty,new WData.Binding(nameof(ColumnOption.Label)));
        check.SetBinding(Controls.Primitives.ToggleButton.IsCheckedProperty,new WData.Binding(nameof(ColumnOption.Visible)){Mode=WData.BindingMode.TwoWay});
        check.SetBinding(SW.UIElement.IsEnabledProperty,new WData.Binding(nameof(ColumnOption.CanToggle)));
        check.SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(0,2,0,2));
        columns.ItemTemplate=new SW.DataTemplate{VisualTree=check};
        columns.SetBinding(Controls.ItemsControl.ItemsSourceProperty,new WData.Binding("Shell."+nameof(ShellViewModel.Columns)));
        // The reset button sits above the long list so it is visible without scrolling.
        var reset=Action(UiText.Current["ResetColumns"],ResetColumnsCommand);reset.Margin=new SW.Thickness(0,0,0,8);
        return new Controls.StackPanel{Children={reset,Label(UiText.Current["ShowColumns"]),columns}};
    }
}

internal sealed class ScanSettings(ISettingsService settings,ShellViewModel shell) : SettingsCategory(settings)
{
    public override string Name=>UiText.Current["Scanning"];
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.ArrowSync24;
    public ShellViewModel Shell=>shell;

    internal override SW.FrameworkElement CreateView()=>new Controls.StackPanel{Children={
        Check(UiText.Current["BackgroundScanning"],"Shell."+nameof(ShellViewModel.BackgroundScan)),
        Check(UiText.Current["Subfolders"],"Shell."+nameof(ShellViewModel.Recursive))}};
}

internal sealed partial class FileSettings(ISettingsService settings,AppPaths paths) : SettingsCategory(settings)
{
    public override string Name=>UiText.Current["FilesAndFolders"];
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.Folder24;
    public string DataFolder=>paths.Directory;
    public string LogFolder=>paths.Logs;
    public string DefaultQuickPlay=>LibraryWorkspace.QuickPlayExe("");
    public double? LogRetentionDays
    {
        get=>Settings.Current.LogRetentionDays;
        set { if(value is >=1 and <=3650 && (int)value!=Settings.Current.LogRetentionDays)Change(()=>Settings.Current.LogRetentionDays=(int)value.Value);OnPropertyChanged(); }
    }
    public string QuickPlayPath
    {
        get=>Settings.Current.QuickPlayPath;
        set { value=value.Trim(); if(value!=Settings.Current.QuickPlayPath)Change(()=>Settings.Current.QuickPlayPath=value);OnPropertyChanged();OnPropertyChanged(nameof(QuickPlayProblem)); }
    }
    // The path is still saved, so a drive that is connected later works; the line only warns.
    public string QuickPlayProblem=>QuickPlayPath!="" && !File.Exists(QuickPlayPath) ? UiText.Current["FileNotFound"] : "";
    [RelayCommand] void OpenDataFolder()=>Change(()=>LibraryWorkspace.OpenFolder(DataFolder));
    [RelayCommand] void OpenLogFolder()=>Change(()=>LibraryWorkspace.OpenFolder(Directory.CreateDirectory(LogFolder).FullName));
    [RelayCommand] void BrowseQuickPlay()
    {
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=UiText.Current["ChooseQuickPlay"],Filter="Program (*.exe)|*.exe",
            FileName=QuickPlayPath=="" ? "" : Path.GetFileName(QuickPlayPath),
            InitialDirectory=Path.GetDirectoryName(QuickPlayPath=="" ? DefaultQuickPlay : QuickPlayPath)};
        if(dialog.ShowDialog(SW.Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault())==true)QuickPlayPath=dialog.FileName;
    }

    internal override SW.FrameworkElement CreateView()
    {
        var retention=Number(nameof(LogRetentionDays),UiText.Current["DeleteOlderErrorLogsDays"],3650,30);

        var quickPlay=new Ui.TextBox{PlaceholderText=Path.GetFileName(DefaultQuickPlay)};
        var defaultPath=new Controls.TextBlock{Text=DefaultQuickPlay,TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,4,0,0)};
        void ShowDefault()=>defaultPath.Visibility=string.IsNullOrWhiteSpace(quickPlay.Text)?SW.Visibility.Visible:SW.Visibility.Collapsed;
        quickPlay.TextChanged+=(_,_)=>ShowDefault();
        ShowDefault();
        SW.Automation.AutomationProperties.SetName(quickPlay,"QuickPlay");
        quickPlay.SetBinding(Controls.TextBox.TextProperty,new WData.Binding(nameof(QuickPlayPath)){Mode=WData.BindingMode.TwoWay,UpdateSourceTrigger=WData.UpdateSourceTrigger.LostFocus});
        return new Controls.StackPanel{Children={
            Label(UiText.Current["DataFolder"]),PathRow(DataFolder,UiText.Current["DataFolder"],false,DialogButton(UiText.Current["Open"],UiText.Current["OpenDataFolder"],OpenDataFolderCommand)),
            Label(UiText.Current["LogFolder"]),PathRow(LogFolder,UiText.Current["LogFolder"],false,DialogButton(UiText.Current["Open"],UiText.Current["OpenLogFolder"],OpenLogFolderCommand)),
            Label(UiText.Current["DeleteErrorLogsOlderThanDays"]),retention,
            Label("QuickPlay"),Row(quickPlay,DialogButton(UiText.Current["Browse"],UiText.Current["BrowseForQuickPlay"],BrowseQuickPlayCommand)),
            new Controls.TextBlock{Text=UiText.Current["LeaveBlankToUseQuickPlayNextToMyLibrary"],TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,4,0,0)},
            defaultPath,
            DialogFrame.ErrorLine(nameof(QuickPlayProblem))}};
    }

}

// Inställningar → Ångra: Bekräfta radering, how long and how much history is kept, and where it is saved.
internal sealed partial class UndoSettings(ISettingsService settings,LibraryWorkspace workspace) : SettingsCategory(settings)
{
    public override string Name=>UiText.Current["Undo"];
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.ArrowUndo24;
    public bool ConfirmDelete
    {
        get=>Settings.Current.ConfirmDelete;
        set { if(value!=Settings.Current.ConfirmDelete)Change(()=>Settings.Current.ConfirmDelete=value);OnPropertyChanged(); }
    }
    public double? Days { get=>Settings.Current.UndoDays; set { if(value is >=1 and <=3650 && (int)value!=Settings.Current.UndoDays)Limits((int)value.Value,Settings.Current.UndoMegabytes);OnPropertyChanged(); } }
    public double? Megabytes { get=>Settings.Current.UndoMegabytes; set { if(value is >=1 and <=100000 && (int)value!=Settings.Current.UndoMegabytes)Limits(Settings.Current.UndoDays,(int)value.Value);OnPropertyChanged(); } }
    public string Location=>Path.GetDirectoryName(workspace.History.File)!;
    public string Size
    {
        get
        {
            try{
                var (bytes,steps)=workspace.History.Size();
                return UiText.Format("HistorySizeSummary",steps,bytes/1048576.0);
            }
            catch(Microsoft.Data.Sqlite.SqliteException ex){return ex.Message;}
        }
    }
    void Limits(int days,int megabytes)=>Change(()=>workspace.SetHistoryLimits(days,megabytes));
    [RelayCommand] void Clear()=>Change(workspace.ClearHistory);
    [RelayCommand] void ShowHistory()=>Change(workspace.ShowHistory);
    [RelayCommand] void OpenLocation()=>Change(()=>LibraryWorkspace.OpenFolder(Location));
    [RelayCommand] void MoveLocation()
    {
        var picker=new Microsoft.Win32.OpenFolderDialog{Title=UiText.Current["ChooseUndoHistoryFolder"],InitialDirectory=Location};
        if(picker.ShowDialog(SW.Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault())!=true)return;
        Change(()=>workspace.MoveHistory(picker.FolderName));
        OnPropertyChanged(nameof(Location));
    }
    void HistoryChanged()=>OnPropertyChanged(nameof(Size));

    internal override SW.FrameworkElement CreateView()
    {
        var size=new Controls.TextBlock{Margin=new SW.Thickness(0,4,0,0)};
        size.SetBinding(Controls.TextBlock.TextProperty,new WData.Binding(nameof(Size)));
        var buttons=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,
            Children={Action(UiText.Current["ClearHistory"],ClearCommand),Action(UiText.Current["ShowHistory"],ShowHistoryCommand)}};
        buttons.Children[1].SetValue(SW.FrameworkElement.MarginProperty,new SW.Thickness(8,16,0,0));
        var view=new Controls.StackPanel{Children={
            Check(UiText.Current["ConfirmDeletion"],nameof(ConfirmDelete)),
            Label(UiText.Current["KeepHistoryForDays"]),Number(nameof(Days),UiText.Current["KeepHistoryDays"],3650,7),
            Label(UiText.Current["MaximumSizeMB"]),Number(nameof(Megabytes),UiText.Current["MaximumSizeMBText"],100000,100),
            Label(UiText.Current["HistorySize"]),size,buttons,
            Label(UiText.Current["Location"]),PathRow(nameof(Location),UiText.Current["UndoHistoryLocation"],true,
                DialogButton(UiText.Current["Open"],UiText.Current["OpenUndoHistoryFolder"],OpenLocationCommand),
                DialogButton(UiText.Current["Change"],UiText.Current["ChangeUndoHistoryLocation"],MoveLocationCommand))}};
        view.Loaded+=(_,_)=>{workspace.HistoryChanged+=HistoryChanged;HistoryChanged();};
        view.Unloaded+=(_,_)=>workspace.HistoryChanged-=HistoryChanged;
        return view;
    }
}

internal static class SettingsWindowModule
{
    // The order here is the order in the category list.
    public static IServiceCollection AddSettingsWindow(this IServiceCollection services) => services
        .AddSingleton<ISettingsDialog,SettingsDialog>()
        .AddTransient<SettingsCategory,AppearanceSettings>()
        .AddTransient<SettingsCategory,ColumnSettings>()
        .AddTransient<SettingsCategory,ScanSettings>()
        .AddTransient<SettingsCategory,FileSettings>()
        .AddTransient<SettingsCategory,UndoSettings>()
        .AddTransient<SettingsCategory,ShortcutSettings>();
}
