using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using MyLibrary.Search;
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
    [ObservableProperty,NotifyPropertyChangedFor(nameof(RuleWarning))] int tab;
    [ObservableProperty] bool ribbonMinimized;
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(UndoCommand)),NotifyPropertyChangedFor(nameof(HasHistory))] bool canUndo;
    [ObservableProperty,NotifyCanExecuteChangedFor(nameof(RedoCommand)),NotifyPropertyChangedFor(nameof(HasHistory))] bool canRedo;
    public bool HasHistory=>CanUndo || CanRedo;
    [ObservableProperty] string undoLabel="";
    [ObservableProperty] string redoLabel="";
    // Fluent also uses ToString for the collapsed selection and keyboard search.
    public sealed class RuleChoice(string key) : ObservableObject
    {
        public string Key=>key;
        public string Label=>UiLabels.Label(key);
        public void Refresh()=>OnPropertyChanged(nameof(Label));
        public override string ToString()=>Label;
    }
    static RuleChoice[] Choices(IEnumerable<string> keys)=>keys.Select(key=>new RuleChoice(key)).ToArray();
    public RuleChoice[] JoinChoices { get; }=Choices(Engine.Joins);
    public RuleChoice[] FieldChoices { get; }=Choices(Engine.SearchFields.Keys);
    public RuleChoice[] ModeChoices { get; private set; }=Choices(Engine.Modes("Alla vanliga"));
    public IReadOnlyList<string> RuleJoins=>Engine.Joins;
    public IReadOnlyList<string> RuleFields { get; }=Engine.SearchFields.Keys.ToArray();
    public IReadOnlyList<string> RuleModes=>Engine.Modes(RuleField);
    public bool DateRule=>RuleField is "Skapad" or "Ändrad";
    public string ValueLabel=>RuleField switch {
        "Storlek"=>UiText.Current["ValueMB"], "Längd"=>UiText.Current["TimeMSs"], "Ändrad" or "Skapad"=>UiText.Current["YYYYMMDD"], _=>UiText.Current["Value"]
    };
    public string RuleHint=>RuleField switch {
        "Storlek"=>UiText.Current["SizeHint"],
        "Längd"=>UiText.Current["DurationHint"],
        "Ändrad" or "Skapad"=>UiText.Current["DateHint"],
        "Sökväg"=>UiText.Current["PathHint"],
        _=>RuleMode is "Större än" or "Mindre än" ? UiText.Current["NumberHint"] : UiText.Current["SearchHint"]
    };
    public string RuleHintWithEmpty=>Engine.SupportsEmpty(RuleField,RuleMode)
        ? RuleHint+"\n"+UiText.Current["EmptyHint"]
        : RuleHint;
    public string RuleWarning=>Tab==1 && !string.IsNullOrWhiteSpace(RuleValue) && !CanAddRule ? RuleHint : "";
    bool CanAddRule=>Engine.ValidValue(RuleField,RuleMode,RuleValue);
    public bool AutoHide=>docking.AutoHide;
    public bool Floating=>docking.Floating;
    public string PanelModeLabel=>AutoHide?UiText.Current["Pin"]:UiText.Current["AutoHide"];
    public string DockLabel=>Floating?UiText.Current["DockFolders"]:UiText.Current["FloatFolders"];

    public ShellViewModel(IWorkspace workspace,ISettingsService settings,ISettingsDialog settingsDialog,IDockingService docking,ILogger<ShellViewModel> logger)
    {
        this.workspace=workspace;this.settings=settings;this.settingsDialog=settingsDialog;this.docking=docking;this.logger=logger;
        tab=Math.Clamp(settings.Current.Tab,0,2);
        ribbonMinimized=settings.Current.RibbonMinimized;
        workspace.NavigationChanged+=RefreshFolders;
        workspace.CommandsChanged+=RefreshCommands;
        UiText.Current.PropertyChanged+=LanguageChanged;
        docking.Changed+=DockingChanged;
        RefreshFolders();
        RefreshCommands();
    }

    void LanguageChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {
        if(e.PropertyName!=nameof(UiText.CultureName))return;
        foreach(var choice in JoinChoices.Concat(FieldChoices).Concat(ModeChoices))choice.Refresh();
        foreach(var option in Columns)option.RefreshLabel();
        RefreshFolders();
        ScanLabel=workspace.ScanLabel;
        Count=workspace.Count;
        UndoLabel=workspace.UndoLabel;
        RedoLabel=workspace.RedoLabel;
        RulePreview=workspace.RulePreview;
        OnPropertyChanged(nameof(ValueLabel));
        OnPropertyChanged(nameof(RuleHintWithEmpty));
        OnPropertyChanged(nameof(RuleWarning));
        DockingChanged();
    }

    public IReadOnlyList<MenuEntry> HiddenLibraries=>workspace.HiddenLibraries;
    public bool HasHiddenLibraries=>HiddenLibraries.Count>0;
    [RelayCommand] void ShowLibrary(MenuEntry entry)=>entry.Run?.Invoke();

    void RefreshFolders()
    {
        refreshingFolders=true;
        try
        {
            OnPropertyChanged(nameof(HiddenLibraries));
            OnPropertyChanged(nameof(HasHiddenLibraries));
            var entries=workspace.Folders;
            bool Same(IReadOnlyList<FolderNode> nodes,IReadOnlyList<FolderEntry> items)=>
                nodes.Count==items.Count && nodes.Zip(items).All(pair=>
                    pair.First.Key==pair.Second.Key && pair.First.Name==pair.Second.Name &&
                    pair.First.Icon==pair.Second.Icon && pair.First.Hint==pair.Second.Hint && Same(pair.First.Children,pair.Second.Children));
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
    partial void OnRuleFieldChanged(string value)
    {
        var mode=RuleModes.Contains(RuleMode)?RuleMode:RuleModes[0];
        OnPropertyChanged(nameof(RuleModes));
        ModeChoices=Choices(RuleModes);
        OnPropertyChanged(nameof(ModeChoices));
        RuleMode=mode;
        // A new ItemsSource can clear the selection even when the old mode still applies.
        OnPropertyChanged(nameof(RuleMode));
        OnPropertyChanged(nameof(ValueLabel));
        OnPropertyChanged(nameof(DateRule));
        RuleOptionsChanged();
    }
    void RuleOptionsChanged()
    {
        OnPropertyChanged(nameof(RuleHint));
        OnPropertyChanged(nameof(RuleHintWithEmpty));
        OnPropertyChanged(nameof(RuleWarning));
        ExecuteWorkspaceCommand.NotifyCanExecuteChanged();
        SyncRuleInput();
    }
    partial void OnRuleModeChanged(string value)=>RuleOptionsChanged();
    partial void OnRuleValueChanged(string value){OnPropertyChanged(nameof(RuleWarning));SyncRuleInput();}
    partial void OnTabChanged(int value)=>settings.Current.Tab=value;
    partial void OnRibbonMinimizedChanged(bool value)=>settings.Current.RibbonMinimized=value;
    void Run(Action action)
    {
        try { action();Error=""; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or
            System.Data.Common.DbException or ArgumentException)
        {
            logger.LogError(ex,"Kommandot i skalet misslyckades");
            Error=UiLabels.Diagnostic(ex.Message);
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
        WorkspaceCommand.AddRule=>CanAddRule,WorkspaceCommand.Scan=>ScanEnabled,
        WorkspaceCommand.BatchEdit or WorkspaceCommand.RenameFromTag or WorkspaceCommand.ImportFromName=>CanChangeFiles,_=>true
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
        Error=UiLabels.Diagnostic(exception.Message);
    }
    public void Dispose()
    {
        workspace.NavigationChanged-=RefreshFolders;
        workspace.CommandsChanged-=RefreshCommands;
        UiText.Current.PropertyChanged-=LanguageChanged;
        docking.Changed-=DockingChanged;
    }
}
