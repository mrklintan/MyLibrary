using MyLibrary.Data;
using MyLibrary.Search;
using MyLibrary.Scanning;
using MyLibrary.App;
using MyLibrary.Audio;
using PreviewPlayer = MyLibrary.Shell.Player.PreviewPlayer;

namespace MyLibrary.Shell.Workspace;

// The library workspace behind the shell: navigation tree, list rows, scanning, cell edits and the tool commands.
internal sealed partial class LibraryWorkspace : IWorkspace, IDisposable
{
    // One navigation node; the folder pane shows these through Folders.
    sealed class NavNode(string key,string text,string hint="",NavNode? parent=null)
    {
        public string Key=>key;
        public string Text=>text;
        public string Hint=>hint;
        public NavNode? Parent=>parent;
        public bool Expanded;
        public List<NavNode> Children {get;}=[];
        // The path below the root node, separated like a tree view's FullPath.
        public string Path=>parent?.Parent==null ? text : parent.Path+"\\"+text;
        public NavNode Add(string childKey,string childText,string childHint=""){var node=new NavNode(childKey,childText,childHint,this);Children.Add(node);return node;}
        public IEnumerable<NavNode> Descendants()=>Children.SelectMany(child=>child.Descendants().Prepend(child));
        public void Reveal(){for(var node=parent;node!=null;node=node.Parent)node.Expanded=true;}
        // False for a node left over from a tree that BuildTree has since replaced.
        public bool IsBelow(NavNode top){var node=this;while(node.Parent!=null)node=node.Parent;return node==top;}
    }

    readonly PreviewPlayer player;
    readonly ILibrary db;
    readonly IScanner scanner;
    readonly ILibraryExport exporter;
    readonly Func<IPreviewAudio> createAudio;
    readonly App.Settings state;
    readonly string settingsPath;
    NavNode root=new("",UiText.Current["AllLibrariesText"]);
    NavNode? selected;
    bool built;
    readonly Tracks.LibraryList list = new();
    RuleInput ruleInput = new("OCH", Engine.Fields.Keys.First(), "Innehåller", "");
    readonly System.Windows.Threading.DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(240) };
    internal readonly ScanService Scan;
    string statusText = UiText.Current["Ready"];
    int? rowCount;
    static string HistoryFileCount(int count)=>count==1?"1 fil":$"{count:N0} filer";
    static string FileCount(int count) => count == 1 ? UiText.Current["Text1File"] : UiText.Format("FileCountText",count);
    bool closing, disposed;
    int revision;
    string? pendingRootSelection;
    bool gridShowsPlaylist;
    internal LibraryWorkspace(ILibrary library, IScanner scanner, ILibraryExport exporter, Func<IPreviewAudio> createAudio, string path,
        App.Settings? sharedSettings=null)
    {
        db = library; this.scanner=scanner; this.exporter=exporter;
        this.createAudio=createAudio;
        settingsPath = path; state = sharedSettings??App.Settings.Load(path);
        var migrated=db.MigrateSearchLibraries(state.RootNames);
        if(migrated.Count>0){
            string RestoreKey(string key){
                var (view,dir)=Scope(key);
                return view.HasValue && migrated.TryGetValue((view.Value,dir),out var node)?ViewKey(-node):key;
            }
            state.Folder=RestoreKey(state.Folder);
            state.Expanded=state.Expanded.Select(RestoreKey).ToList();
        }
        Scan=new ScanService(scanner,db,state,settingsPath,new ScanHooks(()=>writing || renaming,()=>fullReloadPending,
            ()=>pendingRootSelection ?? Scope(state.Folder).Dir,()=>built && root.Children.Count==0));
        Scan.ProgressChanged+=s=>SetStatus(s.Phase switch {
            ScanPhase.Starting=>UiText.Current["ScanningLibrary"],
            ScanPhase.Progress=>UiText.Format("ScanProgress",s.Detail),
            ScanPhase.Empty=>UiText.Current["ChooseAddFolderToGetStarted"],
            ScanPhase.Completed when s.Result is {} result=>UiText.Format("ScanSummary",DateTime.Now,result.Changed,result.Errors,result.LastError??""),
            ScanPhase.Paused=>UiText.Current["ScanningPaused"],
            ScanPhase.Cancelled=>UiText.Current["ScanCanceled"],
            _=>UiText.Format("ScanError",UiLabels.Diagnostic(s.Detail))
        });
        Scan.Committed+=ScanCommitted;
        Scan.Changed+=()=>CommandsChanged?.Invoke();
        // The shell hosts the player in its own dock panel.
        player=new PreviewPlayer(createAudio());
        player.Failed+=SetStatus;
        player.UseTrackSelection(ToggleSelectedTrack);
        player.SetPlaybackShortcut(Tracks.ListShortcut.Listen.Gesture(state));
        list.ShowPlayerStatus(player);
        InstallMenus(); InstallCollectionDrag(); InstallCellEditor();
        list.List.SelectionChanged+=(_,_)=>CommandsChanged?.Invoke();
        OpenHistory();
        refresh.Tick += async (_, _) => { refresh.Stop(); await LoadRows(!fullReloadPending); };
    }
    internal Tracks.LibraryList List=>list;
    internal PreviewPlayer Player=>player;
    internal void Start()
    {
        BuildTree(); ChangedRules(); if(state.ScanPaused)SetStatus(UiText.Current["ScanningPaused"]); QueueSelectedFolder();
        ShowHistoryNotice();
    }
    internal bool PrepareClose()
    {
        if (writing || !CloseShellWindows()) return false;
        CaptureColumns();
        state.Expanded = AllNodes().Where(n => n.Expanded).Select(n => n.Key).ToList();
        state.Save(settingsPath);
        closing = true; Scan.Close();
        refresh.Stop();
        return true;
    }
    public bool TryClose()
    {
        if(!PrepareClose())return false;
        Dispose();
        return true;
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;closing=true;
        refresh.Stop();
        Scan.Dispose();
        player.Dispose();
        CloseShellWindows();
        hold.Stop();
    }
    void ApplyFolderSelection()
    {
        pendingRootSelection=null;state.Folder=selected?.Key??"";
        ReloadFolderView();QueueSelectedFolder();NavigationChanged?.Invoke();
    }
    IEnumerable<NavNode> AllNodes()=>root.Descendants().Prepend(root);
    void AddRule()
    {
        var r=ruleInput;
        if(!Engine.ValidValue(r.Field,r.Mode,r.Value))return;
        state.Rules.Add(new(r.Field,r.Mode,r.Value.Trim(),r.Join));
        ruleInput=r with { Value="" };
        ChangedRules();
    }
    void UndoRule() { if (state.Rules.Count == 0) return; var r = state.Rules[^1]; state.Rules.RemoveAt(state.Rules.Count - 1); ruleInput = new(r.Join, r.Field, r.Mode, r.Value); ChangedRules(); }
    void ChangedRules() { ReloadFolderView();CommandsChanged?.Invoke(); }
    void SetStatus(string text) { statusText = text; CommandsChanged?.Invoke(); }
    void Schedule() { fullReloadPending=true; QueueRefresh(); }
    void QueueRefresh() { revision++; refresh.Stop(); refresh.Start(); }
    async Task LoadRows(bool incremental=false)
    {
        if (writing || cellInput != null || pressed != null) { QueueRefresh(); return; }
        int version = revision;
        try
        {
            incremental &= list.Table != null;
            var paths = incremental ? pendingPaths.ToArray() : null;
            if (paths is { Length:0 }) return;
            var request = CurrentQuery(paths,showMissing:true);
            var rows = await Task.Run(() => db.Query(request)); if (closing || version != revision) return;
            if (cellInput != null || pressed != null || writing) { QueueRefresh(); return; }
            pendingPaths.Clear(); fullReloadPending=false;
            if (incremental) { ApplyScanRows(rows,paths!); return; }
            if(rows.Columns.Contains("Dublettgrupp"))rows.ExtendedProperties["view"]=Scope(state.Folder).Id;
            IncludeMovedRows(rows);
            rows.PrimaryKey = [rows.Columns["Sökväg"]!];
            bool playlist=CollectionId(selected) is long current && playlistIds.Contains(current);
            MigrateColumnWidths(); CaptureColumns();
            if (!playlist && state.Sort=="") rows.DefaultView.Sort=rows.Columns.Contains("Dublettgrupp")?"Dublettgrupp, Artist, Titel, Filnamn":"Artist, Titel, Filnamn";
            gridShowsPlaylist=playlist; list.Bind(rows);
            list.ApplyLayout(state.Columns);
            PlaceLeadingColumns(state.Columns);
            if (!playlist && state.Sort!="") list.Sort(state.Sort,state.Descending);
            RestoreEditedCell();
            if (keepSelection is {} keep) { keepSelection=null; list.Select(keep); } else list.SelectFirst();
            rowCount=rows.Rows.Count;
            CommandsChanged?.Invoke();
            Scan.Start(false);
        }
        catch (Exception ex) { if (!closing) SetStatus(UiLabels.Diagnostic(ex.Message)); }
    }
    static int ToLogical(int width, double dpi) => (int)Math.Round(width * 96.0 / dpi);
    void MigrateColumnWidths()
    {
        if (state.ColumnsInDip) return;
        double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(list).PixelsPerInchX;
        state.Columns = state.Columns.Select(c => c with { Width = ToLogical(c.Width, dpi) }).ToList();
        state.ColumnsInDip = true;
    }
    // A playlist's order and a duplicate group lead the list unless the saved layout places them.
    void PlaceLeadingColumns(IReadOnlyList<ColumnState> saved)
    {
        if(gridShowsPlaylist && list.Column("#") is {} number && !saved.Any(c=>c.Name=="#"))number.DisplayIndex=0;
        if(list.Column("Dublettgrupp") is {} group && !saved.Any(c=>c.Name=="Dublettgrupp"))group.DisplayIndex=0;
    }
    void CaptureColumns()
    {
        if (list.List.Columns.Count == 0) return;
        state.Columns = list.CaptureLayout(); state.ColumnsInDip = true;
        if (gridShowsPlaylist) return;
        var sort = list.SortState; state.Sort = sort?.Name ?? ""; state.Descending = sort?.Descending == true;
    }
    bool IsHidden(string key)=>state.HiddenLibraries.Contains(key,StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<MenuEntry> HiddenLibraries { get; private set; }=[];

    void SetHidden(string key,bool hide)
    {
        if(hide)state.HiddenLibraries.Add(key);
        else state.HiddenLibraries.RemoveAll(k=>StringComparer.OrdinalIgnoreCase.Equals(k,key));
        BuildTree();
        state.Save(settingsPath);
        ReloadFolderView();
    }

    void BuildTree()
    {
        var expanded = built ? AllNodes().Where(n => n.Expanded).Select(n => n.Key).ToList() : state.Expanded;
        root = new("", UiText.Current["AllLibrariesText"]); built = true;
        var map = new Dictionary<string, NavNode>(StringComparer.OrdinalIgnoreCase);
        var roots=db.Paths("roots");
        AddMusicTree(root,db.MusicDirectories(),roots,map);
        AddCollectionTree(root,map);
        duplicateViews.Clear();
        foreach(var view in db.Views()){
            var parent=view.Parent is long id ? map.GetValueOrDefault(ViewKey(-id),root) : root;
            var node=parent.Add(ViewKey(view.Id),view.Name);map[node.Key]=node;
            if(view.Duplicates)duplicateViews.Add(view.Id);
            AddMusicTree(node,view.Dirs,roots,map,view.Id);
        }
        var hidden=root.Children.Where(n=>IsHidden(n.Key)).ToArray();
        var hiddenEntries=hidden.Select(n=>(n.Key,n.Text)).Concat(roots.Where(r=>IsHidden(r) && !map.ContainsKey(r))
            .Select(r=>(Key:r,Text:state.RootNames.GetValueOrDefault(r,r))));
        HiddenLibraries=hiddenEntries.Select(n=>Entry(n.Text,Wpf.Ui.Controls.SymbolRegular.Eye24,()=>SetHidden(n.Key,false))).ToArray();
        foreach(var node in hidden){
            root.Children.Remove(node);
            foreach(var item in node.Descendants().Prepend(node))map.Remove(item.Key);
        }
        if(pendingRootSelection!=null && map.ContainsKey(pendingRootSelection)){state.Folder=pendingRootSelection;pendingRootSelection=null;}
        foreach (var p in expanded) if (map.TryGetValue(p, out var n)) n.Expanded=true;
        root.Expanded=true; selected = map.GetValueOrDefault(state.Folder) ?? root; state.Folder = selected.Key;
        NavigationChanged?.Invoke();
    }
    // Shows the selected node in the folder pane after it was selected or created by a command.
    void RevealSelected(bool expand=false)
    {
        if(selected==null)return;
        selected.Reveal();
        if(expand)selected.Expanded=true;
        NavigationChanged?.Invoke();
    }
    void AddRoot()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = UiText.Current["ChooseALibraryFolder"] };
        if (!ShowPicker(dialog)) return; var p = Path.TrimEndingDirectorySeparator(dialog.FolderName);
        db.AddRoot(p);
        state.HiddenLibraries.RemoveAll(k=>StringComparer.OrdinalIgnoreCase.Equals(k,p));
        pendingRootSelection=p; BuildTree(); Schedule(); Scan.Start(true,true);
    }
}
