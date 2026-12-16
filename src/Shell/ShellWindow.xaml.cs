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
        Closing+=OnClosing;
    }
    void OnUndoClick(object sender,SW.RoutedEventArgs e)
    {
        // The drop-down arrow is a ToggleButton inside the SplitButton, and its Click bubbles here: it opens the menu instead of undoing.
        if(!ReferenceEquals(e.OriginalSource,sender))
        {
            if(UndoButton.Flyout is SW.Controls.ContextMenu menu)
            {
                menu.PlacementTarget=UndoButton;menu.Placement=SW.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
            }
            return;
        }
        if(model.UndoCommand.CanExecute(null))model.UndoCommand.Execute(null);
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
