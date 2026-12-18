using MyLibrary.Data;
using SW = System.Windows;
using WInput = System.Windows.Input;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    HashSet<long> playlistIds=[];
    void ShowDjSet(DjSet.DjSetWindow form)
    {
        form.PlaylistSaved+=id=>{
            SelectResult(-id);
        };
        ShowWorkspaceWindow(form);
    }
    Dictionary<long,Library.CollectionNode> collections=[];
    static long? CollectionId(NavNode? node)=>node!=null && Scope(node.Key).Id is <0 and long id ? -id : null;

    void AddCollectionTree(NavNode all,Dictionary<string,NavNode> map)
    {
        playlistIds=db.PlaylistIds();
        collections=db.Collections().ToDictionary(n=>n.Id);
        var children=collections.Values.ToLookup(n=>n.ParentId);
        void Add(NavNode parent,long? id){
            foreach(var item in children[id]){
                var key=ViewKey(-item.Id);
                var node=parent.Add(key,playlistIds.Contains(item.Id)?"♫  "+item.Name:item.Name,
                    playlistIds.Contains(item.Id)?UiText.Current["DJPlaylist"]:item.ParentId==null?UiText.Current["CustomLibrary"]:UiText.Current["VirtualFolder"]);
                map[key]=node;
                Add(node,item.Id);
            }
        }
        Add(all,null);
    }
    void CreateCollection(long? parent)
    {
        RenameTreeLabel(parent==null?UiText.Current["NewLibraryText"]:UiText.Current["NewFolder"],"",name=>{
            state.Folder=ViewKey(-db.NewCollection(name,parent));
            ReloadFolderView();
        });
        RevealSelected();
    }
    IReadOnlyList<MenuEntry> CollectionMenu(NavNode node,long id)
    {
        var item=collections[id];bool root=item.ParentId==null;
        bool playlist=playlistIds.Contains(id);
        return [
            playlist ? Entry(UiText.Current["EditPlaylist"],Ui.SymbolRegular.Edit24,()=>ShowDjSet(new DjSet.DjSetWindow(db,"",Folders,"",state,createAudio,id,item.Name)))
                : Entry(UiText.Current["NewFolderText"],Ui.SymbolRegular.FolderAdd24,()=>CreateCollection(id)),
            Entry(playlist?UiText.Current["RenamePlaylist"]:root?UiText.Current["RenameLibrary"]:UiText.Current["RenameFolder"],Ui.SymbolRegular.Rename24,
                ()=>RenameTreeLabel(UiText.Current["Rename"],item.Name,name=>db.RenameCollection(id,name))),
            Entry(UiText.Current["RepairBrokenLinks"],Ui.SymbolRegular.LinkEdit24,()=>OpenLinkRepair(id)),
            ..SourceEntries(ViewKey(-id)),
            ExportMenu(id,item.Name,false),Separator,
            Entry(playlist?UiText.Current["DeletePlaylist"]:root?UiText.Current["RemoveLibrary"]:UiText.Current["RemoveFolder"],Ui.SymbolRegular.Delete24,()=>{
                var current=db.Collections().Single(n=>n.Id==id);
                string? warning=current.Children>0?UiText.Format("ConfirmRemoveTree",current.Name):
                    current.Links>0?UiText.Format("ConfirmRemoveFolder",current.Name,current.Links):null;
                if(warning!=null && !Confirm(warning+UiText.Current["MusicFilesWillRemainOnDisk"],UiText.Current["ConfirmRemoval"],SW.MessageBoxImage.Warning))return;
                db.RemoveCollection(id,current.Children>0 || current.Links>0,current.Children>0);
                state.Folder=node.Parent?.Key ?? "";BuildTree();ReloadFolderView();
            })];
    }
    string[] dragTracks=[];
    NavNode? movingFolder;
    bool CanDropOn(NavNode? node)
    {
        if(node==null)return false;
        var target=CollectionId(node);
        if(movingFolder==null)return target.HasValue && dragTracks.Length>0;
        if(target.HasValue && playlistIds.Contains(target.Value))return false;
        if(target==null && node!=root)return false;
        if(!movingFolder.IsBelow(root) || movingFolder.Parent==node)return false;
        for(var ancestor=node;ancestor!=null;ancestor=ancestor.Parent)
            if(ancestor==movingFolder)return false;
        return true;
    }
    void DropOn(NavNode? node)
    {
        if(!CanDropOn(node))return;
        var parent=CollectionId(node);
        TryCommand(()=>{
            if(movingFolder!=null && Scope(movingFolder.Key).Id is long id){
                if(id<0)db.MoveCollection(-id,parent);
                else db.MoveView(id,parent);
                state.Folder=ViewKey(id);
                BuildTree();RevealSelected();ReloadFolderView();
            }else if(parent is long dest){
                db.CollectionFiles(dest,dragTracks,true);
                SetStatus(UiText.Format("LinkedFiles",FileCount(dragTracks.Length),collections[dest].Name));
                if(CollectionId(selected)!=null)ScanCommitted(dragTracks,false);
            }
        });
    }
    void InstallCollectionDrag()
    {
        const string format=IWorkspace.DragFormat;
        var grid=list.List;
        SW.Point? listStart=null;
        grid.PreviewMouseLeftButtonDown+=(_,e)=>{
            listStart=null;dragTracks=[];
            if(e.ClickCount!=1 || WInput.Keyboard.Modifiers!=WInput.ModifierKeys.None ||
                Tracks.LibraryList.CellAt(e.OriginalSource) is not var (row,_))return;
            listStart=e.GetPosition(grid);
            dragTracks=grid.SelectedItems.Contains(row) ? list.SelectedRows.Select(FilePath).ToArray() : [FilePath(row)];
        };
        grid.PreviewMouseLeftButtonUp+=(_,_)=>{if(listStart!=null){listStart=null;dragTracks=[];}};
        grid.PreviewMouseMove+=(_,e)=>{
            if(e.LeftButton!=WInput.MouseButtonState.Pressed || listStart is not SW.Point p || cellInput!=null)return;
            var at=e.GetPosition(grid);
            if(Math.Abs(at.X-p.X)<SW.SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(at.Y-p.Y)<SW.SystemParameters.MinimumVerticalDragDistance)return;
            listStart=null;StopHold();
            if(dragTracks.Length>1)list.Select(dragTracks.ToHashSet(StringComparer.OrdinalIgnoreCase));
            if(dragTracks.Length==0)return;
            try{SW.DragDrop.DoDragDrop(grid,new SW.DataObject(format,"MyLibrary"),SW.DragDropEffects.Link);}
            finally{EndDrag();}
        };
    }
}
