using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MyLibrary.Shell.Navigation;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Workspace;

namespace MyLibrary.Shell;

internal sealed partial class ShellViewModel : ObservableObject,IDisposable
{
    readonly IWorkspace workspace;
    readonly ISettingsService settings;
    readonly ISettingsDialog settingsDialog;
    readonly IDockingService docking;
    readonly ILogger<ShellViewModel> logger;
    bool refreshingFolders, refreshingCommands;
    [ObservableProperty] IReadOnlyList<FolderNode> folders=[];
    [ObservableProperty] string error="";
    [ObservableProperty] IReadOnlyList<ColumnOption> columns=[];
    [ObservableProperty] string scanLabel="";
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(ExecuteWorkspaceCommand))] bool scanEnabled;
    [ObservableProperty] bool backgroundScan;
    [ObservableProperty] string searchText="";
    [ObservableProperty] bool recursive;
    [ObservableProperty] string rulePreview="";
    [ObservableProperty] string count="";
    [ObservableProperty] string status="";
    [ObservableProperty] bool scanning;
    [ObservableProperty] bool saving;
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(ExecuteWorkspaceCommand))] bool canChangeFiles;
    [ObservableProperty] string ruleJoin="OCH";
    [ObservableProperty] string ruleField="Alla vanliga";
    [ObservableProperty] string ruleMode="Innehåller";
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(ExecuteWorkspaceCommand))] string ruleValue="";
    [ObservableProperty] int tab;
    [ObservableProperty] bool ribbonMinimized;
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(UndoCommand)),NotifyPropertyChangedFor(nameof(HasHistory),nameof(UndoOpacity))] bool canUndo;
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(RedoCommand)),NotifyPropertyChangedFor(nameof(HasHistory))] bool canRedo;
    public bool HasHistory=>CanUndo || CanRedo;
    // Only Gör om left: the arrow is dimmed like a disabled button while the drop-down still opens.
    public double UndoOpacity=>CanUndo?1:0.4;
    [ObservableProperty] string undoLabel="";
    [ObservableProperty] string redoLabel="";
    public IReadOnlyList<string> RuleJoins { get; }=["OCH","ELLER"];
    public IReadOnlyList<string> RuleFields { get; }=MyLibrary.Search.Engine.Fields.Keys.ToArray();
    public IReadOnlyList<string> RuleModes { get; }=["Innehåller","Är exakt","Börjar med"];
    public bool AutoHide=>docking.AutoHide;
    public bool Floating=>docking.Floating;
    public string PanelModeLabel=>AutoHide?"Nåla fast":"Dölj automatiskt";
    public string DockLabel=>Floating?"Docka mappar":"Frigör mappar";

    public ShellViewModel(IWorkspace workspace,ISettingsService settings,ISettingsDialog settingsDialog,IDockingService docking,ILogger<ShellViewModel> logger)
    {
        this.workspace=workspace;this.settings=settings;this.settingsDialog=settingsDialog;this.docking=docking;this.logger=logger;
        tab=Math.Clamp(settings.Current.Tab,0,2);
        ribbonMinimized=settings.Current.RibbonMinimized;
        workspace.NavigationChanged+=RefreshFolders;
        workspace.CommandsChanged+=RefreshCommands;
        docking.Changed+=DockingChanged;
        RefreshFolders();
        RefreshCommands();
    }

    void RefreshFolders()
    {
        refreshingFolders=true;
        try
        {
            var entries=workspace.Folders;
            bool Same(IReadOnlyList<FolderNode> nodes,IReadOnlyList<FolderEntry> items)=>
                nodes.Count==items.Count && nodes.Zip(items).All(pair=>
                    pair.First.Key==pair.Second.Key && pair.First.Name==pair.Second.Name &&
                    pair.First.Hint==pair.Second.Hint && Same(pair.First.Children,pair.Second.Children));
            void Update(IEnumerable<FolderNode> nodes)
            {
                foreach(var node in nodes){node.IsSelected=node.Key==workspace.SelectedFolder;Update(node.Children);}
            }
            if(Same(Folders,entries))Update(Folders);
            else Folders=entries.Select(entry=>new FolderNode(entry,workspace.SelectedFolder)).ToArray();
        }
        finally{refreshingFolders=false;}
    }
    void DockingChanged()
    {
        OnPropertyChanged(nameof(AutoHide));OnPropertyChanged(nameof(Floating));
        OnPropertyChanged(nameof(PanelModeLabel));OnPropertyChanged(nameof(DockLabel));
    }
    // Values read back from the workspace must not be sent to it again half-updated.
    void RefreshCommands()
    {
        refreshingCommands=true;
        try { ReadCommands(); }
        finally { refreshingCommands=false; }
    }
    void ReadCommands()
    {
        ScanLabel=workspace.ScanLabel;ScanEnabled=workspace.ScanEnabled;BackgroundScan=workspace.BackgroundScan;
        SearchText=workspace.SearchText;Recursive=workspace.Recursive;RulePreview=workspace.RulePreview;
        Count=workspace.Count;Status=workspace.Status;Scanning=workspace.Scanning;Saving=workspace.Saving;CanChangeFiles=workspace.CanChangeFiles;
        CanUndo=workspace.CanUndo;CanRedo=workspace.CanRedo;UndoLabel=workspace.UndoLabel;RedoLabel=workspace.RedoLabel;
        var input=workspace.RuleInput;
        RuleJoin=input.Join;RuleField=input.Field;RuleMode=input.Mode;RuleValue=input.Value;
        var current=workspace.Columns;
        if(Columns.Count!=current.Count || Columns.Zip(current).Any(pair=>pair.First.Name!=pair.Second.Name ||
            pair.First.Visible!=pair.Second.Visible || pair.First.CanToggle!=pair.Second.CanToggle))
            Columns=current.Select(column=>new ColumnOption(column,(name,visible)=>Run(()=>workspace.SetColumnVisible(name,visible)))).ToArray();
    }
    partial void OnBackgroundScanChanged(bool value){if(!refreshingCommands)Run(()=>workspace.SetBackgroundScan(value));}
    partial void OnSearchTextChanged(string value){if(!refreshingCommands)Run(()=>workspace.SetSearch(value,Recursive));}
    partial void OnRecursiveChanged(bool value){if(!refreshingCommands)Run(()=>workspace.SetSearch(SearchText,value));}
    void SyncRuleInput(){if(!refreshingCommands)    workspace.SetRuleInput(new(RuleJoin,RuleField,RuleMode,RuleValue));}
    partial void OnRuleJoinChanged(string value)=>SyncRuleInput();
    partial void OnRuleFieldChanged(string value)=>SyncRuleInput();
    partial void OnRuleModeChanged(string value)=>SyncRuleInput();
    partial void OnRuleValueChanged(string value)=>SyncRuleInput();
    partial void OnTabChanged(int value)=>settings.Current.Tab=value;
    partial void OnRibbonMinimizedChanged(bool value)=>settings.Current.RibbonMinimized=value;
    void Run(Action action)
    {
        try { action();Error=""; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or
            System.Data.Common.DbException or ArgumentException)
        {
            logger.LogError(ex,"Kommandot i skalet misslyckades");
            Error=ex.Message;
        }
    }
    [RelayCommand] void SelectFolder(FolderNode? folder)
    {
        if(!refreshingFolders && folder!=null && !string.Equals(folder.Key,workspace.SelectedFolder,StringComparison.OrdinalIgnoreCase))
            Run(()=>workspace.SelectFolder(folder.Key));
    }
    [RelayCommand(CanExecute=nameof(CanUndo))] void Undo()=>Run(()=>{workspace.Undo();RefreshCommands();});
    [RelayCommand(CanExecute=nameof(CanRedo))] void Redo()=>Run(()=>{workspace.Redo();RefreshCommands();});
    [RelayCommand] void OpenSettings()=>Run(settingsDialog.Show);
    [RelayCommand] void ShowFolders()=>Run(docking.ShowFolders);
    [RelayCommand] void ToggleAutoHide()=>Run(docking.ToggleAutoHide);
    [RelayCommand] void ToggleDock()=>Run(docking.ToggleFloat);
    bool CanExecuteWorkspace(WorkspaceCommand command)=>command switch {
        WorkspaceCommand.AddRule=>!string.IsNullOrWhiteSpace(RuleValue),WorkspaceCommand.Scan=>ScanEnabled,
        WorkspaceCommand.RenameFromTag or WorkspaceCommand.ImportFromName=>CanChangeFiles,_=>true
    };
    [RelayCommand(CanExecute=nameof(CanExecuteWorkspace))]
    void ExecuteWorkspace(WorkspaceCommand command)=>Run(()=>
    {
        workspace.SetRuleInput(new(RuleJoin,RuleField,RuleMode,RuleValue));
        workspace.Execute(command);
        RefreshCommands();
    });
    public void ReportError(Exception exception)
    {
        logger.LogError(exception,"Skalets fönster kunde inte uppdateras");
        Error=exception.Message;
    }
    public void Dispose()
    {
        workspace.NavigationChanged-=RefreshFolders;
        workspace.CommandsChanged-=RefreshCommands;
        docking.Changed-=DockingChanged;
    }
}
