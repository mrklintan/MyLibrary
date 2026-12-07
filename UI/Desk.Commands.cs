using System.Collections.Specialized;
using System.Diagnostics;
using MyLibrary.Data;
using MyLibrary.App;
using MyLibrary.Scanning;

namespace MyLibrary.UI;

public partial class Desk
{
    readonly ContextMenuStrip fileMenu = new(), folderMenu = new(), hiddenRootsMenu=new(), columnMenu = new();
    string[] menuFiles = [];
    string menuFolder = "";
    Task<ScanResult>? activePass;
    bool renaming;

    void InstallMenus(Control view)
    {
        var columns = new Button { Text = "▥  Kolumner", AutoSize = true, FlatStyle = FlatStyle.Flat };
        columns.Click += (_,_) => ShowColumns(columns,new Point(0,columns.Height));
        view.Controls.Add(columns);

        string menuKey="";
        AddSourceCommands(folderMenu,()=>menuKey);

        var branchMenu=new ContextMenuStrip();AddSourceCommands(branchMenu,()=>menuKey);
        Disposed+=(_,_)=>branchMenu.Dispose();
        AddCommand(folderMenu,"Öppna Explorer","\uE838",()=> OpenFolder(menuFolder));
        AddCommand(folderMenu,"Öppna med Quick Play","\uE768",()=> OpenInQuickPlay(menuFolder));
        folderMenu.Items.Add(new ToolStripSeparator());
        var rootLabel = AddCommand(folderMenu,"Döp om biblioteksmapp…","\uE8AC",()=>RenameRootLabel(menuFolder));
        var renameFolder = AddCommand(folderMenu,"Döp om mapp…","\uE8AC",()=> RenameItem(menuFolder,true));
        var removeSeparator = new ToolStripSeparator();
        folderMenu.Items.Add(removeSeparator);
        var removeFolder = AddCommand(folderMenu,"Ta bort bibliotek…","\uE738",()=>RemoveLibraryRoot(menuFolder));
        long menuView=0;
        string menuViewName="";
        var openDuplicates=AddCommand(savedMenu,"Öppna dubletter…","\uE8A5",()=>ReviewDuplicateGroup(menuView,0));
        AddSourceCommands(savedMenu,()=>menuKey);
        AddCommand(savedMenu,"Döp om bibliotek…","\uE8AC",()=>RenameSavedFolder(menuView,menuViewName));
        AddExportMenu(savedMenu,()=>(menuView,menuViewName),true);
        savedMenu.Items.Add(new ToolStripSeparator());
        AddCommand(savedMenu,"Ta bort bibliotek…","\uE738",()=>{
            if(tree.SelectedNode?.Nodes.Count>0 && MessageBox.Show(this,$"Ta bort biblioteket {menuViewName} med alla resultatmappar? Musikfilerna ligger kvar.","Ta bort bibliotek",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            db.RemoveView(menuView);BuildTree();ReloadFolderView();
        });
        tree.NodeMouseClick += (_,e) => {
            if(e.Button != MouseButtons.Right || e.Node?.Tag is not string path) return;
            menuKey=path;
            if(path.Length==0){
                while(hiddenRootsMenu.Items.Count>0)hiddenRootsMenu.Items[0].Dispose();
                AddCommand(hiddenRootsMenu,"Nytt bibliotek…","\uE8B7",()=>CreateCollection(null));
                AddSourceCommands(hiddenRootsMenu,()=>menuKey);
                var visible=e.Node.Nodes.Cast<TreeNode>().Select(n=>n.Tag as string).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach(var root in db.Paths("roots").Where(r=>!visible.Contains(r)))
                    AddCommand(hiddenRootsMenu,"Ta bort bibliotek…  "+root,"\uE738",()=>RemoveLibraryRoot(root));
                StyleMenu(hiddenRootsMenu);hiddenRootsMenu.Show(tree,e.Location);
                return;
            }
            tree.SelectedNode = e.Node;
            if(CollectionId(e.Node) is long collection){ShowCollectionMenu(e.Node,collection,e.Location);return;}
            var scope=Scope(path);
            if(scope.Id is long id){
                if(scope.Dir.Length==0){openDuplicates.Visible=duplicateViews.Contains(id);menuView=id;menuViewName=e.Node.Text;savedMenu.Show(tree,e.Location);}
                else{StyleMenu(branchMenu);branchMenu.Show(tree,e.Location);}
                return;
            }
            menuFolder = scope.Dir;
            bool isRoot = e.Node.Parent == tree.Nodes[0];
            rootLabel.Visible = isRoot;
            renameFolder.Text = isRoot ? "Döp om mapp på disken…" : "Döp om mapp…";
            renameFolder.Enabled = Path.GetDirectoryName(menuFolder) != null;
            removeFolder.Visible = removeSeparator.Visible = e.Node.Parent == tree.Nodes[0];
            removeFolder.Enabled = !writing && !renaming;
            folderMenu.Show(tree,e.Location);
        };

        CellAddress? menuCell = null;
        long reviewView=0, reviewGroup=0;
        var review=AddCommand(fileMenu,"Granska dublettgrupp…","\uE8A5",()=>ReviewDuplicateGroup(reviewView,reviewGroup));
        var repair=AddCommand(fileMenu,"Reparera död länk…","\uE71B",()=>{
            if(CollectionId(tree.SelectedNode) is long id && menuCell!=null)OpenLinkRepair(id,menuCell.Path);
        });
        var unlink=AddCommand(fileMenu,"Ta bort fillänk från denna mapp","\uE738",()=>{
            if(CollectionId(tree.SelectedNode) is long id){db.CollectionFiles(id,menuFiles,false);BuildTree();ReloadFolderView();}
        });
        var open = AddCommand(fileMenu,"Öppna","\uE8E5",()=> OpenFile(menuFiles[0]));
        open.ShortcutKeyDisplayString = "Enter";
        var copy = AddCommand(fileMenu,"Kopiera","\uE8C8",()=> CopyFiles(menuFiles));
        copy.ShortcutKeyDisplayString = "Ctrl+C";
        var edit = AddCommand(fileMenu,"Redigera","\uE70F",()=> { if (menuCell!=null) EditAt(menuCell); });
        edit.ShortcutKeyDisplayString = "F2";
        var show = AddCommand(fileMenu,"Visa i Explorer","\uE838",()=>ShellFile.Reveal(menuFiles[0]));
        fileMenu.Items.Add(new ToolStripSeparator());
        var rename = AddCommand(fileMenu,"Döp om…","\uE8AC",()=> RenameItem(menuFiles[0],false));
        grid.CellMouseDown += (_,e) => {
            if(e.Button!=MouseButtons.Right || e.ColumnIndex<0) return;
            var here = grid.PointToClient(Cursor.Position);
            if(e.RowIndex<0){ ShowColumns(grid,here); return; }
            var row=grid.Rows[e.RowIndex];
            if(!row.Selected) {
                grid.ClearSelection(); grid.CurrentCell=row.Cells[e.ColumnIndex]; row.Selected=true;
            }
            review.Visible=row.DataBoundItem is System.Data.DataRowView bound && bound.DataView.Table?.ExtendedProperties["view"] is long
                && row.Cells["Dublettgrupp"].Value is long;
            if(review.Visible || review.Available){
                reviewView=(long)((System.Data.DataRowView)row.DataBoundItem!).DataView.Table!.ExtendedProperties["view"]!;
                reviewGroup=(long)row.Cells["Dublettgrupp"].Value!;
            }
            menuFiles=grid.SelectedRows.Cast<DataGridViewRow>().Select(FilePath).ToArray();
            unlink.Visible=CollectionId(tree.SelectedNode)!=null;
            menuCell = new(FilePath(row),grid.Columns[e.ColumnIndex].Name);
            open.Enabled=show.Enabled=rename.Enabled=menuFiles.Length==1;
            repair.Visible=IsMissingLink(row);
            if(IsMissingLink(row))open.Enabled=show.Enabled=rename.Enabled=false;
            copy.Enabled=!grid.SelectedRows.Cast<DataGridViewRow>().Any(IsMissingLink);
            edit.Enabled = !IsMissingLink(row) && !writing && !renaming && Library.Editable(menuCell.Field,menuCell.Path);
            fileMenu.Show(grid,here);
        };
        grid.CellMouseDoubleClick += (_,e) => {
            if(e.Button!=MouseButtons.Left || e.ColumnIndex<0 || e.RowIndex<0)return;
            var row=grid.Rows[e.RowIndex];
            if(IsMissingLink(row) && CollectionId(tree.SelectedNode) is long collection){TryCommand(()=>OpenLinkRepair(collection,FilePath(row)));return;}
            if(grid.Columns[e.ColumnIndex].Name=="Dublettgrupp" && row.DataBoundItem is System.Data.DataRowView bound
                && bound.DataView.Table?.ExtendedProperties["view"] is long viewId && row.Cells[e.ColumnIndex].Value is long group)
                TryCommand(()=>ReviewDuplicateGroup(viewId,group));
            else TryCommand(()=>OpenFile(FilePath(row)));
        };
        Disposed += (_,_) => {fileMenu.Dispose();folderMenu.Dispose();columnMenu.Dispose();savedMenu.Dispose();};
    }

    static void CopyFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        var files = new StringCollection();
        files.AddRange(paths);
        var data = new DataObject();
        data.SetFileDropList(files);
        using var effect = new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy));
        data.SetData("Preferred DropEffect", effect);
        Clipboard.SetDataObject(data,true,5,100);
    }

    static string FilePath(DataGridViewRow row) => (string)row.Cells["Sökväg"].Value!;
    static void RequireFile(string path) { if(!File.Exists(path)) throw new FileNotFoundException("Filen finns inte längre.",path); }
    static void OpenFile(string path) {
        RequireFile(path);
        Process.Start(new ProcessStartInfo(ShellFile.ForOpen(path)){UseShellExecute=true,Verb="open"})?.Dispose();
    }
    static string ExplorerPath()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    static void OpenFolder(string path) {
        if(!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
        var info=new ProcessStartInfo(ExplorerPath()){UseShellExecute=false};
        info.ArgumentList.Add(path); Process.Start(info)?.Dispose();
    }
    static void OpenInQuickPlay(string path) {
        path=Path.GetFullPath(path);
        if(!Directory.Exists(path))RequireFile(path);
        using var process = Process.GetCurrentProcess();
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        string channel = $"QuickPlay.Folder.v1.{identity.User!.Value}.{process.SessionId}";
        using var pipe = new System.IO.Pipes.NamedPipeClientStream(".",channel,System.IO.Pipes.PipeDirection.Out,System.IO.Pipes.PipeOptions.CurrentUserOnly);
        try {
            pipe.Connect(80);
            using var writer = new StreamWriter(pipe);
            writer.WriteLine(path);
            return;
        } catch(TimeoutException) { /* Start the player if there is no listener yet. */ }
        var exe=Path.Combine(AppContext.BaseDirectory,"QuickPlay","QuickPlay.WinUI.exe");
        if(!File.Exists(exe)) throw new FileNotFoundException("QuickPlay saknas i programmets undermapp QuickPlay.",exe);
        var info=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
        info.ArgumentList.Add(path); Process.Start(info)?.Dispose();
    }
    ToolStripMenuItem AddCommand(ContextMenuStrip menu,string title,Action action) =>
        (ToolStripMenuItem)menu.Items.Add(title,null,(_,_)=>TryCommand(action));
    ToolStripMenuItem AddCommand(ContextMenuStrip menu,string title,string glyph,Action action)
    {
        var item = AddCommand(menu,title,action);
        item.Tag = glyph;
        return item;
    }

    async void RemoveLibraryRoot(string path)
    {
        if (writing || renaming || closing) return;
        string question = $"Vill du ta bort den här mappen från biblioteket?\n\n{path}\n\nMappen och filerna ligger kvar på disken.";
        if (MessageBox.Show(this,question,"Ta bort mapp",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        writing = true;
        try
        {
            folderJobs.Clear(); deferredFull=null; deferCurrentFull=false;
            restart = restartManual = false;
            scanPass?.Cancel();
            if (scanning && activePass != null)
                try { await activePass; } catch (OperationCanceledException) { }
            ClearScanPause();
            bool removed = await Task.Run(()=>db.RemoveRoot(path));
            state.RootNames.Remove(path);
            if (lastChange is {} change && !db.Paths("roots").Any(r=>Library.UnderRoot(Path.GetDirectoryName(change.Path)!,r)))
            {
                lastChange = null;
                change.Dispose();
            }
            BuildTree();
            ReloadFolderView();
            status.Text = removed ? $"Tog bort {path} från biblioteket." : "Mappen har redan tagits bort från biblioteket.";
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Ta bort mapp",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        finally
        {
            writing = false;

        }
    }

    void TryCommand(Action action) {
        try { action(); } catch(Exception ex) { MessageBox.Show(this,ex.Message,"MyLibrary",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
    void ShowColumns(Control owner,Point where) {
        while(columnMenu.Items.Count>0) columnMenu.Items[0].Dispose();
        foreach(var col in grid.Columns.Cast<DataGridViewColumn>().OrderBy(c=>c.DisplayIndex)) {
            var item=AddCommand(columnMenu,col.HeaderText,()=>{col.Visible=!col.Visible;CaptureColumns();});
            item.Checked=col.Visible;
            item.Enabled=!col.Visible || grid.Columns.GetColumnCount(DataGridViewElementStates.Visible)>1;
        }
        if(columnMenu.Items.Count>0)columnMenu.Show(owner,where);
    }
    async void RenameItem(string source,bool folder) {
        if(renaming || writing || closing)return;
        using var dialog=new Form{Text=folder?"Döp om mapp":"Döp om fil",FormBorderStyle=FormBorderStyle.FixedDialog,
            ClientSize=new Size(470,110),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,
            Font=Font};
        var input=new TextBox{Text=Path.GetFileName(source),Bounds=new Rectangle(14,14,442,30)};
        var ok=new Button{Text="Döp om",Bounds=new Rectangle(254,60,95,32),DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat};
        var cancel=new Button{Text="Avbryt",Bounds=new Rectangle(360,60,95,32),DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
        dialog.Controls.AddRange([input,ok,cancel]);dialog.AcceptButton=ok;dialog.CancelButton=cancel;
        dialog.Shown+=(_,_)=>input.Select(0,folder?input.TextLength:Path.GetFileNameWithoutExtension(source).Length);
        if(ShowThemedDialog(dialog,this)!=DialogResult.OK || input.Text==Path.GetFileName(source))return;
        renaming=true;
        try {
            folderJobs.Clear(); deferredFull=null; deferCurrentFull=false;
            restart=false;scanPass?.Cancel();
            if(activePass!=null){try{await activePass;}catch(OperationCanceledException){}}
            if(closing)return;
            string dest=db.Rename(source,input.Text,folder);
            if(folder){
                state.RootNames=state.RootNames.ToDictionary(pair=>Library.Rebase(pair.Key,source,dest),pair=>pair.Value);
                state.Folder=RebaseTreeKey(state.Folder,source,dest);
                state.Expanded=Nodes(tree.Nodes).Where(n=>n.IsExpanded).Select(n=>RebaseTreeKey((string)n.Tag!,source,dest)).ToList();
                tree.Nodes.Clear(); BuildTree();
            }
            status.Text="Nytt namn: "+Path.GetFileName(dest); Schedule();
        } catch(Exception ex){if(!closing)MessageBox.Show(this,ex.Message,dialog.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally{renaming=false;if(!closing)StartScan(false);}
    }
}



