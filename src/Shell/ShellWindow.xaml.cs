using System.ComponentModel;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell;

internal partial class ShellWindow : Ui.FluentWindow
{
    readonly ShellViewModel model;
    readonly LibraryWorkspace workspace;
    readonly ISettingsService settings;
    readonly DockingService docking;
    public ShellWindow(ShellViewModel model,LibraryWorkspace workspace,ISettingsService settings,IThemeService theme,DockingService docking)
    {
        this.model=model;this.workspace=workspace;this.settings=settings;this.docking=docking;
        InitializeComponent();
        DataContext=model;
        docking.Initialize(Docking,new FolderPane(model,workspace),workspace.List,workspace.Player);
        workspace.Player.SeekWithArrows(this);
        WindowLayout.Restore(this,settings.Current);
        SourceInitialized+=(_,_)=>{
            workspace.SetOwner(this);
            theme.ApplyWindow(this);
        };
        Loaded+=(_,_)=>{workspace.Start();docking.RestoreLegacy(this);};
        UiText.Current.PropertyChanged+=LanguageChanged;
        Closed+=(_,_)=>UiText.Current.PropertyChanged-=LanguageChanged;
        Closing+=OnClosing;
    }
    void LanguageChanged(object? sender,PropertyChangedEventArgs e)
    {
        if(e.PropertyName!=nameof(UiText.CultureName))return;
        docking.UpdateTitles();
        workspace.List.RefreshHeaders();
        workspace.Player.RefreshLanguage();
    }

    void OnShowLibrary(object sender,SW.RoutedEventArgs e)
    {
        if(sender is SW.FrameworkElement {DataContext:MenuEntry entry})model.ShowLibraryCommand.Execute(entry);
    }

    void OpenHistoryMenu(object sender,SW.RoutedEventArgs e)
    {
        HistoryArrow.ContextMenu.PlacementTarget=HistoryArrow;
        HistoryArrow.ContextMenu.IsOpen=true;
    }

    void OnRuleDateSelected(object sender,SW.Controls.SelectionChangedEventArgs e)
    {
        if(sender is not SW.Controls.Calendar {SelectedDate: DateTime day} calendar)return;
        model.RuleValue=day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        DateMenu.IsDropDownOpen=false;
        calendar.SelectedDate=null;
    }
    void OnRuleKeyDown(object sender,SW.Input.KeyEventArgs e)
    {
        if(e.Key!=SW.Input.Key.Enter || !model.ExecuteWorkspaceCommand.CanExecute(WorkspaceCommand.AddRule))return;
        model.ExecuteWorkspaceCommand.Execute(WorkspaceCommand.AddRule);e.Handled=true;
    }
    void OnClosing(object? sender,CancelEventArgs e)
    {
        try
        {
            settings.Current.ShellPlacement=WindowLayout.CapturePlacement(this);
            settings.Current.Maximized=WindowState==SW.WindowState.Maximized;
            docking.Capture();
            if(!workspace.TryClose())e.Cancel=true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            model.ReportError(ex);
            e.Cancel=true;
        }
    }
}
