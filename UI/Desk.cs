using MyLibrary.Data;
using MyLibrary.Search;
using MyLibrary.Scanning;
using MyLibrary.App;
using System.ComponentModel;

namespace MyLibrary.UI;

public partial class Desk : Form
{
    readonly Library db;
    readonly Settings state;
    readonly string settingsPath;
    readonly RibbonStrip tabs = new() { Dock = DockStyle.Top, Height = 91 };
    readonly SplitContainer split = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 6 };
    readonly TreeView tree = new() { Dock = DockStyle.Fill, ShowNodeToolTips = true, HideSelection = false, BorderStyle = BorderStyle.None };
    readonly LibraryGrid grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToOrderColumns = true, MultiSelect = true, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, BorderStyle = BorderStyle.None };
    readonly Panel folders = new() { Dock = DockStyle.Fill, Padding = new(8) };
    readonly Button edge = new() { Text="›", AccessibleName="Visa biblioteksmappar", Dock=DockStyle.Left, Width=28, Visible=false };
    readonly System.Windows.Forms.Timer hideFolders = new() { Interval=450 };
    readonly Button dockButton = new() { Dock = DockStyle.Bottom, Height = 32 };
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 29, Padding = new(9, 5, 0, 0) };
    readonly Label count = new() { AutoSize = true, Margin = new(16, 8, 2, 0) };
    readonly TextBox query = new() { Width = 320, PlaceholderText = "Sök filnamn, artist, titel, album" };
    readonly CheckBox recursive = new() { AutoSize = true, Text = "Inkludera undermappar", Margin = new(16, 7, 0, 0) };
    readonly ComboBox field = Choice(135, Engine.Fields.Keys.ToArray()), mode = Choice(107, ["Innehåller", "Är exakt", "Börjar med"]), join = Choice(81, ["OCH", "ELLER"]);
    readonly TextBox value = new() { Width = 170, PlaceholderText = "Sökvärde" };
    readonly TextBox preview = new() { Dock = DockStyle.Top, ReadOnly = true, BorderStyle = BorderStyle.None, Height = 28 };
    readonly CancellationTokenSource stop = new();
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 240 };
    Form? floating; bool scanning, closing, rebuilding, restart; CancellationTokenSource? scanPass;
    int revision;
    string? pendingRootSelection;
    public Desk(Library library, string path)
    {
        db = library; settingsPath = path; state = Settings.Load(path);
        var migrated=db.MigrateSearchLibraries(state.RootNames);
        if(migrated.Count>0){
            string RestoreKey(string key){
                var (view,dir)=Scope(key);
                return view.HasValue && migrated.TryGetValue((view.Value,dir),out var node)?ViewKey(-node):key;
            }
            state.Folder=RestoreKey(state.Folder);
            state.Expanded=state.Expanded.Select(RestoreKey).ToList();
        }
        Text = "MyLibrary  ·  Musikbibliotek"; Font = new("Segoe UI", 10); MinimumSize = new(780, 470);
        StartPosition = FormStartPosition.Manual; Bounds = VisibleBounds(state.Bounds); if (state.Maximized) WindowState = FormWindowState.Maximized;
        var home = Page("Bibliotek"); ActionButton(home, "📁  Lägg till mapp", AddRoot); ActionButton(home,"Nytt bibliotek…",()=>CreateCollection(null)); home.Controls.Add(scanCommand);
        scanCommand.Click+=(_,_)=>TryCommand(HandleScanCommand); UpdateScanCommand();
        InstallBackgroundScan(home);
        ActionButton(home,"Sök dubletter…",OpenDuplicateWizard);
        ActionButton(home,"Genre Cleanup…",()=>TryCommand(OpenGenreCleanup));
        var search = Page("Avancerad sökning"); search.Controls.AddRange([join, field, mode, value]);
        ActionButton(search, "＋ Lägg till", AddRule); ActionButton(search, "Ångra steg", UndoRule); ActionButton(search, "Rensa", () => { state.Rules.Clear(); ChangedRules(); });
        ActionButton(search,"Spara",()=>{
            var request=CurrentQuery();
            var labels=new Dictionary<string,string>(state.RootNames,StringComparer.OrdinalIgnoreCase);
            SaveResult(()=>-db.SaveSearchLibrary(request,labels));
        });
        var view = Page("Visa"); ActionButton(view, "◐  Växla tema", () => { state.Dark = !state.Dark; Theme(); }); ActionButton(view, "▤  Docka / frigör mappar", ToggleDock);
        grid.CellFormatting+=(_,e)=>{
            if(e.RowIndex>=0 && IsMissingLink(grid.Rows[e.RowIndex]))e.CellStyle!.ForeColor=Palette.MissingLink;
            if(e.Value is long number && grid.Columns[e.ColumnIndex].Name is "Längd" or "Storlek"){
                e.Value=MediaColumns.Format(grid.Columns[e.ColumnIndex].Name,number);e.FormattingApplied=true;
            }
        };
        InstallMenus(view); InstallCellEditor(); InstallCollectionDrag(); ConfigureRibbon();
        tabs.SelectedIndex = Math.Clamp(state.Tab, 0, 2);
        var bar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new(6), ColumnCount = 3, RowCount = 1 };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        query.Dock = DockStyle.Fill;
        bar.Controls.Add(query,0,0); bar.Controls.Add(recursive,1,0); bar.Controls.Add(count,2,0);
        split.Panel2.Controls.Add(grid); split.Panel2.Controls.Add(preview); split.Panel2.Controls.Add(bar);
        folders.Controls.Add(tree); folders.Controls.Add(dockButton); folders.Controls.Add(new Label() { Text = "Bibliotek", Height = 34, Dock = DockStyle.Top, Font = new(Font, FontStyle.Bold) });
        split.Panel1.Controls.Add(folders); Controls.Add(split); Controls.Add(tabs); Controls.Add(status); status.Controls.Add(savingResult);
        split.Panel2.Controls.Add(edge); edge.SendToBack();
        dockButton.Text = "Lossa nålen"; dockButton.Click += (_, _) => {
            if(floating!=null) ToggleDock(); else SetAutoHide(!state.AutoHideFolders);
        };
        edge.MouseEnter+=(_,_)=>RevealFolders();
        edge.Click+=(_,_)=>{RevealFolders();tree.Focus();};
        split.Panel2.Resize+=(_,_)=>SizeOverlay();
        hideFolders.Tick+=(_,_)=>{
            if(!Enabled || collectionMenu.Visible || folderMenu.Visible || savedMenu.Visible || hiddenRootsMenu.Visible ||
                folders.RectangleToScreen(folders.ClientRectangle).Contains(Cursor.Position) ||
                edge.RectangleToScreen(edge.ClientRectangle).Contains(Cursor.Position))return;
            folders.Hide(); hideFolders.Stop();
        };
        Disposed+=(_,_)=>hideFolders.Dispose();
        recursive.Checked = state.Recursive; query.Text = state.Text;
        query.TextChanged += (_, _) => ReloadFolderView(); recursive.CheckedChanged += (_, _) => ReloadFolderView();
        tree.AfterSelect += (_, _) => { if (rebuilding) return; pendingRootSelection=null; state.Folder = tree.SelectedNode?.Tag as string ?? ""; ReloadFolderView(); QueueSelectedFolder(); };
        value.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddRule(); } };
        refresh.Tick += async (_, _) => { refresh.Stop(); await LoadRows(!fullReloadPending); };
        Shown += (_, _) => { split.SplitterDistance = Math.Clamp(state.Split, 75, split.Width - 130); BuildTree(); ChangedRules(); if (state.Floating) ToggleDock(); else if(state.AutoHideFolders) SetAutoHide(true); Theme();  if(state.ScanPaused)status.Text="Skanningen är pausad."; QueueSelectedFolder(); };
        FormClosing += (_, e) => { if (writing) { e.Cancel=true; return; } closing = true; stop.Cancel(); if(state.ScanPaused && activePass!=null){try{activePass.GetAwaiter().GetResult();}catch(OperationCanceledException){} } refresh.Stop(); CaptureColumns(); state.Bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; state.Maximized = WindowState == FormWindowState.Maximized; state.Text = query.Text; state.Recursive = recursive.Checked; state.Tab = tabs.SelectedIndex; state.Expanded = Nodes(tree.Nodes).Where(n => n.IsExpanded).Select(n => (string)n.Tag!).ToList(); state.Floating = floating != null; if (floating != null) state.FloatBounds = floating.Bounds; else if(!state.AutoHideFolders) state.Split = split.SplitterDistance; state.Save(settingsPath); };
    }
    static Rectangle VisibleBounds(Rectangle b) => Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(new Rectangle(b.X, b.Y, 80, 32))) ? b : new Rectangle(50, 50, b.Width, b.Height);
    static ComboBox Choice(int width, string[] items) { var c = new ThemedComboBox() { Width = width, DropDownStyle = ComboBoxStyle.DropDownList }; c.Items.AddRange(items); c.SelectedIndex = 0; return c; }
    FlowLayoutPanel Page(string title) { var row = new FlowLayoutPanel() { Dock = DockStyle.Fill, Padding = new(5), AutoScroll = true, WrapContents = false }; tabs.AddPage(title,row); return row; }
    static void ActionButton(Control row, string text, Action action) { var b = new Button() { Text = text, AutoSize = true, Height = 33, FlatStyle = FlatStyle.Flat }; b.Click += (_, _) => action(); row.Controls.Add(b); }
    static IEnumerable<TreeNode> Nodes(TreeNodeCollection nodes) { foreach (TreeNode n in nodes) { yield return n; foreach (var child in Nodes(n.Nodes)) yield return child; } }
    void AddRule() { if (string.IsNullOrWhiteSpace(value.Text)) { value.Focus(); return; } state.Rules.Add(new(field.Text, mode.Text, value.Text.Trim(), join.Text)); value.Clear(); ChangedRules(); }
    void UndoRule() { if (state.Rules.Count == 0) return; var r = state.Rules[^1]; state.Rules.RemoveAt(state.Rules.Count - 1); field.Text = r.Field; mode.Text = r.Mode; join.Text = r.Join; value.Text = r.Value; ChangedRules(); }
    void ChangedRules() { preview.Text = "   " + Engine.Preview(state.Rules); preview.Visible = state.Rules.Count > 0; ReloadFolderView(); }
    void Schedule() { fullReloadPending=true; QueueRefresh(); }
    void QueueRefresh() { revision++; refresh.Stop(); refresh.Start(); }
    async Task LoadRows(bool incremental=false)
    {
        if (writing || cellInput != null || pressed != null) { QueueRefresh(); return; }
        int version = revision;
        try
        {
            incremental &= grid.DataSource is System.Data.DataTable;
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
            if (grid.SortedColumn == null && state.Sort=="") rows.DefaultView.Sort=rows.Columns.Contains("Dublettgrupp")?"Dublettgrupp, Artist, Titel, Filnamn":"Artist, Titel, Filnamn";
            CaptureColumns(); grid.DataSource = rows;
            foreach (var col in state.Columns.OrderBy(c => c.Position)) if (grid.Columns[col.Name] is { } current) { current.Visible = !col.Hidden; current.Width = col.Width; current.DisplayIndex = Math.Clamp(col.Position, 0, grid.Columns.Count - 1); }
            if (state.Columns.Count == 0) foreach (DataGridViewColumn c in grid.Columns) c.Width = c.Name switch { "Filnamn" => 250, "Titel" or "Album" or "Artist" => 175, "Sökväg" => 390, _ => 100 };
            if(grid.Columns["Dublettgrupp"] is {} group && !state.Columns.Any(c=>c.Name=="Dublettgrupp"))group.DisplayIndex=0;
            if (grid.Columns[state.Sort] is { } sorted) grid.Sort(sorted, state.Descending ? ListSortDirection.Descending : ListSortDirection.Ascending);
            RestoreEditedCell(); count.Text = $"{rows.Rows.Count:N0} filer";
            StartScan(false);
        }
        catch (Exception ex) { if (!closing) status.Text = ex.Message; }
    }
    void CaptureColumns() { if (grid.Columns.Count == 0) return; state.Columns = grid.Columns.Cast<DataGridViewColumn>().Select(c => new ColumnState(c.Name, c.Width, c.DisplayIndex, !c.Visible)).ToList(); state.Sort = grid.SortedColumn?.Name ?? ""; state.Descending = grid.SortOrder == SortOrder.Descending; }
    void BuildTree()
    {
        var expanded = tree.Nodes.Count == 0 ? state.Expanded : Nodes(tree.Nodes).Where(n => n.IsExpanded).Select(n => (string)n.Tag!).ToList();
        rebuilding = true; tree.BeginUpdate();
        try
        {
            tree.Nodes.Clear(); var all = tree.Nodes.Add("Alla Bibliotek"); all.Tag = ""; var map = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
            var roots=db.Paths("roots");
            AddMusicTree(all,db.MusicDirectories(),roots,map);
            AddCollectionTree(all,map);
            duplicateViews.Clear();
            foreach(var view in db.Views()){
                var parent=view.Parent is long id ? map.GetValueOrDefault(ViewKey(-id),all) : all;
                var node=parent.Nodes.Add(view.Name); node.Tag=ViewKey(view.Id);map[(string)node.Tag]=node;
                if(view.Duplicates)duplicateViews.Add(view.Id);
                AddMusicTree(node,view.Dirs,roots,map,view.Id);
            }
            if(pendingRootSelection!=null && map.ContainsKey(pendingRootSelection)){state.Folder=pendingRootSelection;pendingRootSelection=null;}
            foreach (var p in expanded) if (map.TryGetValue(p, out var n)) n.Expand(); all.Expand(); tree.SelectedNode = map.GetValueOrDefault(state.Folder) ?? all; state.Folder = (string)tree.SelectedNode.Tag!;
        }
        finally { tree.EndUpdate(); rebuilding = false; }
    }
    void AddRoot()
    {
        using var dialog = new FolderBrowserDialog() { Description = "Välj en biblioteksmapp", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return; var p = Path.TrimEndingDirectorySeparator(dialog.SelectedPath);
        using (var c = db.Open()) Library.Exec(c, "INSERT OR IGNORE INTO roots VALUES($p0)", p);
        pendingRootSelection=p; BuildTree(); Schedule(); StartScan(true,true);
    }
    async void StartScan(bool priority, bool manual=false)
    {
        if (state.ScanPaused || closing || renaming || writing) return;
        if (scanning) {
            if (priority && manual) { restart=true; restartManual=true; scanPass?.Cancel(); }
            return;
        }
        if (!manual && fullReloadPending) return;
        var job = manual ? null : folderJobs.FirstOrDefault();
        var checkpoint=resumeCheckpoint;
        if (!manual && job==null && deferredFull==null) return;
        if (!manual && job==null) { checkpoint=deferredFull; deferredFull=null; manual=true; }
        else if(manual) resumeCheckpoint=null;
        else checkpoint=job!.Checkpoint;
        ScanCheckpoint? interrupted=null;
        activeFolder=job;
        var changedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool foldersChanged=false;
        manualScan=manual;
        scanning = true; UpdateScanCommand(); scanPass = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); var token = scanPass.Token;
        try
        {
            var dir = job?.Path ?? pendingRootSelection ?? Scope(state.Folder).Dir; status.Text = "Skannar biblioteket …"; var last = Environment.TickCount64; long lastFlush=last;
            IProgress<(string[] Paths,bool Folders)> ui = new Progress<(string[] Paths,bool Folders)>(delta=>ScanCommitted(delta.Paths,delta.Folders));
            void Collect(List<string> paths,bool folders)
            {
                changedPaths.UnionWith(paths);
                foldersChanged |= folders;
                if (Environment.TickCount64-lastFlush<1500) return;
                ui.Report((changedPaths.ToArray(),foldersChanged));
                changedPaths.Clear();
                foldersChanged=false;
                lastFlush=Environment.TickCount64;
            }

            var result = await (activePass = Task.Run(() => new Scanner(db).Run(dir,token,p=>{
                if (Environment.TickCount64-last<1800) return;
                last=Environment.TickCount64;
                if (!token.IsCancellationRequested && IsHandleCreated)
                    BeginInvoke(()=>{ if (!closing && !token.IsCancellationRequested) status.Text="Skannar "+p; });
            },Collect,checkpoint,cp=>{interrupted=cp; SaveInterruptedPass(cp);},job?.Path,job?.Recursive ?? true)));
            if (!closing) { status.Text = tree.Nodes.Count == 1 && tree.Nodes[0].Nodes.Count == 0 ? "Välj Lägg till mapp för att börja." : $"Senaste skanning {DateTime.Now:t}   ·   {result.Changed} ändringar   ·   {result.Errors} läsfel   {result.LastError}"; }
        }
        catch (OperationCanceledException) { if (!closing && !restart) status.Text=state.ScanPaused?"Skanningen är pausad.":"Skanningen avbröts."; }
        catch (Exception ex) { if (!closing) status.Text = "Skanning: " + ex.Message; }
        finally
        {
            if (job!=null) {
                if(interrupted!=null && !state.ScanPaused) job.Checkpoint=interrupted;
                else folderJobs.Remove(job);
            } else if(interrupted!=null && deferCurrentFull && !state.ScanPaused) deferredFull=interrupted;
            deferCurrentFull=false;
            activeFolder=null;
            scanning=false; scanPass.Dispose(); scanPass=null; UpdateScanCommand();
            if (!closing)
            {
                ScanCommitted(changedPaths,foldersChanged);
                bool again=restart, explicitScan=restartManual;
                restart=restartManual=false;
                StartScan(false,again && explicitScan);
            }
        }
    }
    void SizeOverlay()
    {
        if(state.AutoHideFolders && folders.Parent==split.Panel2)
            folders.SetBounds(edge.Right,0,Math.Min(state.Split,Math.Max(1,split.Panel2.ClientSize.Width-edge.Right)),split.Panel2.ClientSize.Height);
    }

    void RevealFolders()
    {
        if(!state.AutoHideFolders)return;
        SizeOverlay(); folders.Show(); folders.BringToFront(); hideFolders.Start();
    }

    void SetAutoHide(bool enable)
    {
        hideFolders.Stop();
        if(enable){
            state.Split=split.SplitterDistance;
            folders.Hide(); folders.Dock=DockStyle.None;
            split.Panel2.Controls.Add(folders); split.Panel1Collapsed=true;
            edge.Show(); dockButton.Text="Nåla fast"; edge.Focus();
        } else {
            edge.Hide(); split.Panel1Collapsed=false;
            split.Panel1.Controls.Add(folders); folders.Dock=DockStyle.Fill; folders.Show();
            split.SplitterDistance=Math.Clamp(state.Split,75,split.Width-130);
            dockButton.Text="Lossa nålen";
        }
        state.AutoHideFolders=enable;
    }

    void ToggleDock()
    {
        if(state.AutoHideFolders && edge.Visible) SetAutoHide(false);
        if (floating == null)
        {
            state.Split = split.SplitterDistance; floating = new Form() { Text = "Bibliotek", StartPosition = FormStartPosition.Manual, Bounds = VisibleBounds(state.FloatBounds), FormBorderStyle = FormBorderStyle.SizableToolWindow };
            floating.Controls.Add(folders); split.Panel1Collapsed = true; dockButton.Text = "↙  Docka i huvudfönstret"; floating.FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing && !closing && floating != null) { e.Cancel = true; BeginInvoke(ToggleDock); } }; floating.Show(this);
        }
        else { var window = floating; floating = null; state.FloatBounds = window.Bounds; split.Panel1Collapsed = false; split.Panel1.Controls.Add(folders); window.Dispose(); dockButton.Text = "Lossa nålen"; }
        Theme();
    }
    void Theme()
    {
        AppTheme.SetWindowsMode(state.Dark);
        Palette.Apply(this);
        if(floating!=null)Palette.Apply(floating);
        ApplyMenuTheme();
        tabs.Invalidate(true);
    }
}




