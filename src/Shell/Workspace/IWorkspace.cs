namespace MyLibrary.Shell.Workspace;

internal sealed record FolderEntry(string Key,string Name,string Hint,bool Expanded,IReadOnlyList<FolderEntry> Children,string Icon="");
internal enum WorkspaceCommand { AddRoot,NewCollection,Scan,Duplicates,GenreCleanup,AddRule,UndoRule,ClearRules,SaveSearch,BatchEdit,RenameFromTag,ImportFromName }
internal sealed record RuleInput(string Join,string Field,string Mode,string Value);
internal sealed record WorkspaceColumn(string Name,bool Visible,bool CanToggle);
// One command in a navigation context menu; an entry without Run or Children is a separator.
internal sealed record MenuEntry(string Title,Wpf.Ui.Controls.SymbolRegular Icon,Action? Run,bool Enabled=true,IReadOnlyList<MenuEntry>? Children=null,string Shortcut="")
{
    public static readonly MenuEntry Separator=new("",default,null);
}

internal interface IWorkspace
{
    const string DragFormat="MyLibrary.CollectionDrag";
    event Action? NavigationChanged;
    event Action? CommandsChanged;
    string ScanLabel { get; }
    bool ScanEnabled { get; }
    bool BackgroundScan { get; }
    RuleInput RuleInput { get; }
    string SearchText { get; }
    bool Recursive { get; }
    string RulePreview { get; }
    string Count { get; }
    string Status { get; }
    bool Scanning { get; }
    bool Saving { get; }
    /// <summary>True when files are selected in the list and no write or rename is under way; a run interrupts a scan.</summary>
    bool CanChangeFiles { get; }
    IReadOnlyList<WorkspaceColumn> Columns { get; }
    void Execute(WorkspaceCommand command);
    void SetRuleInput(RuleInput input);
    void SetSearch(string text,bool recursive);
    void SetBackgroundScan(bool enabled);
    void SetColumnVisible(string name,bool visible);
    /// <summary>Shows every column at its default width in the query's order.</summary>
    void ResetColumns();
    IReadOnlyList<FolderEntry> Folders { get; }
    string SelectedFolder { get; }
    void SelectFolder(string key);
    void ExpandFolder(string key,bool expanded);
    IReadOnlyList<MenuEntry> HiddenLibraries { get; }
    IReadOnlyList<MenuEntry> FolderMenu(string key);
    bool BeginFolderDrag(string key);
    bool CanDrop(string key);
    bool DragIsMove { get; }
    void Drop(string key);
    void EndDrag();
    void RefreshFolder();
    bool CanUndo { get; }
    bool CanRedo { get; }
    string UndoLabel { get; }
    string RedoLabel { get; }
    void Undo();
    void Redo();
    bool TryClose();
}
