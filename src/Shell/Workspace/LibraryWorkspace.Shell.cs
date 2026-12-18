using MyLibrary.Search;
using SW = System.Windows;

namespace MyLibrary.Shell.Workspace;

// The IWorkspace contract the shell binds to, plus the owner window for dialogs and tool windows.
partial class LibraryWorkspace
{
    readonly HashSet<SW.Window> shellWindows=[];
    SW.Window? owner;
    nint OwnerHandle=>owner==null ? 0 : new SW.Interop.WindowInteropHelper(owner).Handle;
    bool ShowPicker(Microsoft.Win32.CommonDialog picker)=>(owner!=null ? picker.ShowDialog(owner) : picker.ShowDialog())==true;
    SW.MessageBoxResult ShowMessage(string text,string caption,SW.MessageBoxButton buttons=SW.MessageBoxButton.OK,
        SW.MessageBoxImage icon=SW.MessageBoxImage.Warning,SW.MessageBoxResult defaultResult=SW.MessageBoxResult.None)=>
        Dialogs.MessageDialog.Show(OwnerHandle,state.Dark,text,caption,buttons,icon,defaultResult);
    bool Confirm(string text,string caption,SW.MessageBoxImage icon=SW.MessageBoxImage.Question)=>
        ShowMessage(text,caption,SW.MessageBoxButton.YesNo,icon,SW.MessageBoxResult.No)==SW.MessageBoxResult.Yes;
    internal void SetOwner(SW.Window window)=>owner=window;
    // Non-modal tool windows stay above the shell, follow its theme and close with it.
    void ShowWorkspaceWindow(SW.Window window)
    {
        shellWindows.Add(window);
        window.Closed+=(_,_)=>shellWindows.Remove(window);
        new SW.Interop.WindowInteropHelper(window).Owner=OwnerHandle;
        window.ShowInTaskbar=false;
        window.SourceInitialized+=(_,_)=>Theme.WindowTheme.Apply(window,state.Dark);
        window.Show();
    }
    bool CloseShellWindows()
    {
        foreach(var window in shellWindows.ToArray())window.Close();
        return shellWindows.Count==0;
    }
    public event Action? NavigationChanged;
    public event Action? CommandsChanged;
    public string ScanLabel=>state.ScanPaused?UiText.Current["ResumeScan"]:Scan.Running?UiText.Current["PauseScan"]:UiText.Current["ScanNow"];
    public bool ScanEnabled=>Scan.CanToggle;
    public bool Scanning=>Scan.Running;
    public bool Saving=>pendingResults>0;
    public string Status=>statusText;
    public string Count=>rowCount is {} count?FileCount(count):"";
    public string SearchText=>state.Text;
    public bool Recursive=>state.Recursive;
    public string RulePreview=>state.Rules.Count>0 ? Engine.Preview(state.Rules,UiLabels.Label) : "";
    public void SetSearch(string text,bool recursive)
    {
        if(state.Text==text && state.Recursive==recursive)return;
        state.Text=text;state.Recursive=recursive;
        ReloadFolderView();
    }
    public bool BackgroundScan=>state.BackgroundScan;
    public RuleInput RuleInput=>ruleInput;
    public IReadOnlyList<WorkspaceColumn> Columns
    {
        get
        {
            int visible=list.VisibleColumns.Count();
            return list.List.Columns.OrderBy(column=>column.DisplayIndex).Select(column=>{
                bool shown=column.Visibility==SW.Visibility.Visible;
                return new WorkspaceColumn(Tracks.LibraryList.Name(column),shown,!shown || visible>1);
            }).ToArray();
        }
    }
    public void SetColumnVisible(string name,bool visible)
    {
        var column=list.Column(name)??throw new InvalidOperationException(UiText.Current["TheColumnNoLongerExists"]);
        bool shown=column.Visibility==SW.Visibility.Visible;
        if(!visible && shown && list.VisibleColumns.Count()<=1)
            throw new InvalidOperationException(UiText.Current["AtLeastOneColumnMustBeVisible"]);
        column.Visibility=visible?SW.Visibility.Visible:SW.Visibility.Collapsed;
        CaptureColumns();CommandsChanged?.Invoke();
    }
    public void ResetColumns()
    {
        list.ResetLayout();
        PlaceLeadingColumns([]);
        list.UpdateLayout();
        CaptureColumns();CommandsChanged?.Invoke();
    }
    public void SetRuleInput(RuleInput input)=>ruleInput=input;
    public void Execute(WorkspaceCommand command)
    {
        switch(command)
        {
            case WorkspaceCommand.AddRoot:AddRoot();break;
            case WorkspaceCommand.NewCollection:CreateCollection(null);break;
            case WorkspaceCommand.Scan:HandleScanCommand();break;
            case WorkspaceCommand.Duplicates:OpenDuplicateWizard();break;
            case WorkspaceCommand.GenreCleanup:OpenGenreCleanup();break;
            case WorkspaceCommand.AddRule:AddRule();break;
            case WorkspaceCommand.UndoRule:UndoRule();break;
            case WorkspaceCommand.ClearRules:state.Rules.Clear();ChangedRules();break;
            case WorkspaceCommand.SaveSearch:SaveSearch();break;
            case WorkspaceCommand.BatchEdit:BatchEdit(SelectedFiles());break;
            case WorkspaceCommand.RenameFromTag:RenameFromTag(SelectedFiles());break;
            case WorkspaceCommand.ImportFromName:ImportFromName(SelectedFiles());break;
            default:throw new ArgumentOutOfRangeException(nameof(command));
        }
        CommandsChanged?.Invoke();
    }
    void SaveSearch()
    {
        var request=CurrentQuery();
        var labels=new Dictionary<string,string>(state.RootNames,StringComparer.OrdinalIgnoreCase);
        SaveResult(()=>-db.SaveSearchLibrary(request,labels));
    }
    public string SelectedFolder=>state.Folder;
    public IReadOnlyList<FolderEntry> Folders
    {
        get
        {
            if(!built)return [];
            FolderEntry Entry(NavNode node){
                string icon=node.Parent!=root || MyLibrary.Data.LibraryScope.IsPlaylist(node.Key,playlistIds) ? "" :
                    Scope(node.Key).Id==null ? "Physical" : "Virtual";
                return new(node.Key,node.Key==""?UiText.Current["AllLibrariesText"]:node.Text,node.Hint,node.Expanded,node.Children.Select(Entry).ToArray(),icon);
            }
            return [Entry(root)];
        }
    }
    NavNode? Node(string key)=>AllNodes().FirstOrDefault(node=>string.Equals(node.Key,key,StringComparison.OrdinalIgnoreCase));
    public void SelectFolder(string key)
    {
        if(Node(key) is not {} node)return;
        selected=node;
        if(!string.Equals(state.Folder,key,StringComparison.OrdinalIgnoreCase))ApplyFolderSelection();
    }
    public void ExpandFolder(string key,bool expanded)
    {
        if(Node(key) is {} node)node.Expanded=expanded;
    }
    public bool BeginFolderDrag(string key)
    {
        var node=Node(key);
        if(node==null || Scope(node.Key) is not (not null,""))return false;
        movingFolder=node;
        return true;
    }
    public bool CanDrop(string key)=>CanDropOn(Node(key));
    public bool DragIsMove=>movingFolder!=null;
    public void Drop(string key)=>DropOn(Node(key));
    public void EndDrag(){movingFolder=null;dragTracks=[];}
    public void RefreshFolder()
    {
        if(cellInput!=null)return;
        BuildTree();ReloadFolderView();QueueSelectedFolder(true);
    }
}
