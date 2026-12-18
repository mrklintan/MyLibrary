using System.Collections.Specialized;
using System.Diagnostics;
using MyLibrary.Data;
using MyLibrary.Undo;
using MyLibrary.App;
using MyLibrary.Scanning;
using WControls = System.Windows.Controls;
using Shortcut = MyLibrary.Shell.Tracks.ListShortcut;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace : Tracks.ILibraryListActions
{
    bool renaming;

    static MenuEntry Separator=>MenuEntry.Separator;
    MenuEntry Entry(string title,Ui.SymbolRegular icon,Action run,bool enabled=true)=>new(title,icon,()=>TryCommand(run),enabled);

    // The tree's context menu for a folder, saved search, custom library or the root node.
    public IReadOnlyList<MenuEntry> FolderMenu(string key)
    {
        if(Node(key) is not {} node)return [];
        var entries=FolderActions(key,node);
        if(node.Parent!=root)return entries;
        var menu=entries.ToList();
        menu.Insert(menu.IndexOf(Separator),Entry(UiText.Current["HideLibrary"],Ui.SymbolRegular.EyeOff24,()=>SetHidden(key,true)));
        return menu;
    }

    IReadOnlyList<MenuEntry> FolderActions(string key,NavNode node)
    {
        if(key.Length==0){
            var visible=node.Children.Select(n=>n.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return [Entry(UiText.Current["NewLibrary"],Ui.SymbolRegular.FolderAdd24,()=>CreateCollection(null)),..SourceEntries(key),
                ..db.Paths("roots").Where(r=>!visible.Contains(r) && !IsHidden(r)).Select(root=>Entry(UiText.Current["RemoveLibraryText"]+root,Ui.SymbolRegular.Delete24,()=>RemoveLibraryRoot(root)))];
        }
        if(CollectionId(node) is long collection)return CollectionMenu(node,collection);
        var (id,folder)=Scope(key);
        if(id is long view)return folder.Length==0 ? SavedMenu(node,view) : SourceEntries(key);
        bool isRoot=node.Parent==root;
        List<MenuEntry> entries=[..SourceEntries(key),
            Entry(UiText.Current["OpenFileExplorer"],Ui.SymbolRegular.FolderOpen24,()=>OpenFolder(folder)),
            Entry(UiText.Current["OpenWithQuickPlay"],Ui.SymbolRegular.Play24,()=>OpenInQuickPlay(folder)),
            Separator];
        if(isRoot)entries.Add(Entry(UiText.Current["RenameLibraryFolder"],Ui.SymbolRegular.Rename24,()=>RenameRootLabel(folder)));
        entries.Add(Entry(isRoot?UiText.Current["RenameFolderOnDisk"]:UiText.Current["RenameFolder"],Ui.SymbolRegular.Rename24,()=>RenameItem(folder,true),Path.GetDirectoryName(folder)!=null));
        if(isRoot)entries.AddRange([Separator,Entry(UiText.Current["RemoveLibrary"],Ui.SymbolRegular.Delete24,()=>RemoveLibraryRoot(folder),!writing && !renaming)]);
        return entries;
    }

    void InstallMenus()
    {
        var grid=list.List;
        grid.ContextMenu=listMenu;
        grid.ContextMenuOpening+=(_,e)=>{
            if(Tracks.LibraryList.InHeader(e.OriginalSource))AddColumnItems();
            else if(Tracks.LibraryList.CellAt(e.OriginalSource) is var (row,column))AddFileItems(row,Tracks.LibraryList.Name(column));
            else listMenu.Items.Clear();
            e.Handled=listMenu.Items.Count==0;
        };
        grid.MouseDoubleClick+=(_,e)=>{
            if(e.ChangedButton!=System.Windows.Input.MouseButton.Left || Tracks.LibraryList.CellAt(e.OriginalSource) is not var (row,column))return;
            var model=ListCommands;
            string field=Tracks.LibraryList.Name(column);
            model.Target=Target(row,field) with {Files=[FilePath(row)]};
            if(field=="Dublettgrupp" && !model.Target.Missing && Tracks.LibraryListViewModel.Execute(model.ReviewDuplicatesCommand))return;
            model.Activate();
        };
    }

    static void CopyFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        var files = new StringCollection();
        files.AddRange(paths);
        var data = new System.Windows.DataObject();
        data.SetFileDropList(files);
        data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)System.Windows.DragDropEffects.Copy)));
        System.Windows.Clipboard.SetDataObject(data,true);
    }

    static void RequireFile(string path) { if(!File.Exists(path)) throw new FileNotFoundException(UiText.Current["TheFileNoLongerExists"],path); }
    static void OpenFile(string path) {
        RequireFile(path);
        Process.Start(new ProcessStartInfo(ShellFile.ForOpen(path)){UseShellExecute=true,Verb="open"})?.Dispose();
    }
    static string ExplorerPath()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    internal static void OpenFolder(string path) {
        if(!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
        var info=new ProcessStartInfo(ExplorerPath()){UseShellExecute=false};
        info.ArgumentList.Add(path); Process.Start(info)?.Dispose();
    }
    // An empty setting means the player published next to MyLibrary.
    internal static string QuickPlayExe(string configured)=>string.IsNullOrWhiteSpace(configured)
        ? Path.Combine(AppContext.BaseDirectory,"QuickPlay","QuickPlay.WinUI.exe") : configured.Trim();
    void OpenInQuickPlay(string path) {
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
        var exe=QuickPlayExe(state.QuickPlayPath);
        if(!File.Exists(exe)) throw new FileNotFoundException(string.IsNullOrWhiteSpace(state.QuickPlayPath) ? UiText.Current["QuickPlayIsMissingFromTheQuickPlaySubfol"] : UiText.Current["QuickPlayWasNotFoundAtThePathInSettings"],exe);
        var info=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
        info.ArgumentList.Add(path); Process.Start(info)?.Dispose();
    }
    async void RemoveLibraryRoot(string path)
    {
        if (writing || renaming || closing) return;
        string question = UiText.Format("ConfirmRemoveRoot",path);
        if (!Confirm(question,UiText.Current["RemoveFolderText"])) return;


        writing = true;
        try
        {
            await Scan.Interrupt(true);
            Scan.ClearPause();
            bool removed = await Task.Run(()=>db.RemoveRoot(path));
            state.RootNames.Remove(path);
            BuildTree();
            ReloadFolderView();
            SetStatus(removed ? UiText.Format("RemovedRoot",path) : UiText.Current["TheFolderHasAlreadyBeenRemovedFromTheLib"]);
        }
        catch (Exception ex) { ShowMessage(UiLabels.Diagnostic(ex.Message),UiText.Current["RemoveFolderText"]); }
        finally
        {
            writing = false;

        }
    }

    void TryCommand(Action action) {
        try { action(); } catch(Exception ex) { ShowMessage(UiLabels.Diagnostic(ex.Message),"MyLibrary"); }
    }
    readonly WControls.ContextMenu listMenu=new();
    internal Tracks.LibraryListViewModel ListCommands => listCommands ??= new(this);
    Tracks.LibraryListViewModel? listCommands;

    Tracks.ListTarget Target(System.Data.DataRowView row,string field)
    {
        var rows=list.SelectedRows;
        var files=rows.Contains(row) ? rows : [row];
        (long,long)? duplicate=row.DataView.Table?.ExtendedProperties["view"] is long view && row.Row.Table.Columns.Contains("Dublettgrupp") && row["Dublettgrupp"] is long group ? (view,group) : null;
        return new(FilePath(row),field,files.Select(FilePath).ToArray(),IsMissingLink(row),files.Any(IsMissingLink),CollectionId(selected),duplicate);
    }
    WControls.MenuItem AddItem(string title,Ui.SymbolRegular icon,CommunityToolkit.Mvvm.Input.IRelayCommand? command,string gesture="",WControls.ItemsControl? parent=null)
    {
        var item=new WControls.MenuItem{Header=title,Icon=new Ui.SymbolIcon{Symbol=icon},Command=command,InputGestureText=gesture};
        (parent??listMenu).Items.Add(item);
        return item;
    }
    void AddFileItems(System.Data.DataRowView row,string field)
    {
        listMenu.Items.Clear();
        if(!list.List.SelectedItems.Contains(row))list.SetCurrent(row,field,true);
        var model=ListCommands;
        model.Target=Target(row,field);
        void Add(Shortcut item,WControls.ItemsControl? parent=null)=>
            AddItem(item.Title,item.Symbol,item.Command(model),Shortcut.DisplayGesture(item.Gesture(state)),parent);

        Add(Shortcut.Listen);
        if(model.Target is {Missing:true,Collection:not null})
            AddItem(UiText.Current["RepairBrokenLink"],Ui.SymbolRegular.LinkEdit24,model.RepairLinkCommand,Shortcut.Open.Gesture(state));
        else Add(Shortcut.Open);
        Add(Shortcut.DjSet);
        Add(Shortcut.Copy);
        Add(Shortcut.BatchEdit);
        Add(Shortcut.Reveal);
        if(model.Target.Duplicate!=null)Add(Shortcut.Review);
        listMenu.Items.Add(new WControls.Separator());
        Add(Shortcut.Rename);
        var tagNames=AddItem(UiText.Current["TagsAndFileNames"],Ui.SymbolRegular.TagMultiple24,null);
        Add(Shortcut.RenameFromTag,tagNames);
        Add(Shortcut.ImportFromName,tagNames);
        Add(model.Target.Collection==null?Shortcut.Delete:Shortcut.RemoveLinks);
    }
    void AddColumnItems()
    {
        listMenu.Items.Clear();
        foreach(var column in Columns)
            listMenu.Items.Add(new WControls.MenuItem{Header=UiLabels.Label(column.Name),IsCheckable=true,IsChecked=column.Visible,IsEnabled=column.CanToggle,
                Command=ListCommands.ToggleColumnCommand,CommandParameter=column.Name});
    }

    bool Tracks.ILibraryListActions.CanEdit(string path,string field)=>!writing && !renaming && FindRow(path) is {} row && Editable(row,field);
    bool Tracks.ILibraryListActions.CanTogglePlayback=>cellInput==null && !writing && !renaming && !closing;
    void Tracks.ILibraryListActions.Open(string path)=>OpenFile(path);
    void Tracks.ILibraryListActions.Copy(string[] files)=>CopyFiles(files);
    void Tracks.ILibraryListActions.Edit(string path,string field)=>EditAt(new(path,field));
    void Tracks.ILibraryListActions.Reveal(string path)=>ShellFile.Reveal(path);
    void Tracks.ILibraryListActions.Rename(string path)=>RenameItem(path,false);
    void Tracks.ILibraryListActions.BatchEdit(string[] files)=>BatchEdit(files);
    void Tracks.ILibraryListActions.RenameFromTag(string[] files)=>RenameFromTag(files);
    void Tracks.ILibraryListActions.ImportFromName(string[] files)=>ImportFromName(files);
    void Tracks.ILibraryListActions.CreateDjSet(string path)
    {
        CaptureColumns();
        ShowDjSet(new DjSet.DjSetWindow(db,path,Folders,state.Folder,state,createAudio));
    }
    void Tracks.ILibraryListActions.ReviewDuplicates(long view,long group)=>ReviewDuplicateGroup(view,group);
    void Tracks.ILibraryListActions.RepairLink(long collection,string path)=>OpenLinkRepair(collection,path);
    void Tracks.ILibraryListActions.RemoveLinks(long collection,string[] files){db.CollectionFiles(collection,files,false);BuildTree();ReloadFolderView();}
    void Tracks.ILibraryListActions.Delete(string[] files)=>RecycleFiles(files);
    void Tracks.ILibraryListActions.Refresh()=>RefreshFolder();
    void Tracks.ILibraryListActions.TogglePlayback(string? path){try{if(path==null)ToggleSelectedTrack();else ToggleTrack(path);}catch(Exception ex){SetStatus(UiLabels.Diagnostic(ex.Message));}}
    void Tracks.ILibraryListActions.ToggleColumn(string name)
    {
        if(Columns.FirstOrDefault(c=>c.Name==name) is {} column)SetColumnVisible(name,!column.Visible);
    }
    void Tracks.ILibraryListActions.ShowError(string message)=>ShowMessage(message,"MyLibrary");

    async void RenameItem(string source,bool folder) {
        if(renaming || writing || closing)return;
        string title=folder?UiText.Current["RenameFolderText"]:UiText.Current["RenameFile"];
        var name=Dialogs.TextPrompt.Ask(OwnerHandle,state.Dark,title,Path.GetFileName(source),UiText.Current["Rename"],
            folder?Path.GetFileName(source).Length:Path.GetFileNameWithoutExtension(source).Length);
        if(name==null || name==Path.GetFileName(source))return;
        renaming=true;
        try {
            await Scan.Interrupt(true);
            if(closing)return;
            string dest=db.Rename(source,name,folder);
            Record(folder?UndoItem.FolderKind:UndoItem.MoveKind,$"Döpte om {(folder?"mapp":"fil")} {FileTitle(source)} till '{Path.GetFileName(dest)}'",
                [folder ? UndoItem.Folder(source,dest) : UndoItem.Move(source,dest,FileVersion.Read(dest))]);
            if(folder){RebaseFolder(source,dest);BuildTree();}
            SetStatus(UiText.Current["NewNameText"]+Path.GetFileName(dest)); Schedule();
        } catch(Exception ex){if(!closing)ShowMessage(UiLabels.Diagnostic(ex.Message),title);}
        finally{renaming=false;if(!closing)Scan.Start(false);}
    }

    // Keeps library names, the selected folder and the expanded nodes after a folder has been renamed or its rename undone.
    void RebaseFolder(string source,string dest)
    {
        state.RootNames=state.RootNames.ToDictionary(pair=>Library.Rebase(pair.Key,source,dest),pair=>pair.Value);
        state.HiddenLibraries=state.HiddenLibraries.Select(key=>RebaseTreeKey(key,source,dest)).ToList();
        state.Folder=RebaseTreeKey(state.Folder,source,dest);
        state.Expanded=AllNodes().Where(n=>n.Expanded).Select(n=>RebaseTreeKey(n.Key,source,dest)).ToList();
        built=false;
    }
}
