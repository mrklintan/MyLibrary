using MyLibrary.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    static bool IsMissingLink(DataGridViewRow row)=>row.DataBoundItem is System.Data.DataRowView data && Equals(data["Läsfel"],"Död länk");
    readonly ContextMenuStrip collectionMenu=new();
    Dictionary<long,Library.CollectionNode> collections=[];
    static long? CollectionId(TreeNode? node)=>node?.Tag is string key && Scope(key).Id is <0 and long id ? -id : null;

    void AddCollectionTree(TreeNode all,Dictionary<string,TreeNode> map)
    {
        collections=db.Collections().ToDictionary(n=>n.Id);
        var children=collections.Values.ToLookup(n=>n.ParentId);
        void Add(TreeNode parent,long? id){
            foreach(var item in children[id]){
                var key=ViewKey(-item.Id);
                var node=parent.Nodes.Add(item.Name);node.Tag=key;map[key]=node;
                node.ToolTipText=item.ParentId==null?"Eget bibliotek":"Virtuell mapp";
                Add(node,item.Id);
            }
        }
        Add(all,null);
    }
    void CreateCollection(long? parent)
    {
        RenameTreeLabel(parent==null?"Nytt bibliotek":"Ny mapp","",name=>{
            state.Folder=ViewKey(-db.NewCollection(name,parent));
            ReloadFolderView();
        });
        tree.SelectedNode?.EnsureVisible();
    }
    void ShowCollectionMenu(TreeNode node,long id,Point point)
    {
        while(collectionMenu.Items.Count>0)collectionMenu.Items[0].Dispose();
        var item=collections[id];bool root=item.ParentId==null;
        AddCommand(collectionMenu,"Ny mapp…","\uE8B7",()=>CreateCollection(id));
        AddCommand(collectionMenu,root?"Döp om bibliotek…":"Döp om mapp…","\uE8AC",
            ()=>RenameTreeLabel("Döp om",item.Name,name=>db.RenameCollection(id,name)));
        AddCommand(collectionMenu,"Reparera döda länkar…","\uE71B",()=>OpenLinkRepair(id));
        AddSourceCommands(collectionMenu,()=>ViewKey(-id));
        AddExportMenu(collectionMenu,()=>(id,item.Name),false);
        collectionMenu.Items.Add(new ToolStripSeparator());
        AddCommand(collectionMenu,root?"Ta bort bibliotek…":"Ta bort mapp…","\uE738",()=>{
            var current=db.Collections().Single(n=>n.Id==id);
            string? warning=current.Children>0?$"Ta bort {current.Name} med ALLA undermappar och deras fillänkar?":
                current.Links>0?$"Ta bort {current.Name} och dess {current.Links} fillänkar?":null;
            if(warning!=null && MessageBox.Show(this,warning+" Musikfilerna ligger kvar på disken.","Bekräfta borttagning",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            db.RemoveCollection(id,current.Children>0 || current.Links>0,current.Children>0);
            state.Folder=node.Parent?.Tag as string ?? "";BuildTree();ReloadFolderView();
        });
        StyleMenu(collectionMenu);collectionMenu.Show(tree,point);
    }
    string[] dragTracks=[];
    TreeNode? movingFolder;
    TreeNode? dropTarget;
    void SetDropTarget(TreeNode? node)
    {
        if(dropTarget==node)return;
        dropTarget=node;
        tree.Invalidate();
    }

    void InstallCollectionDrag()
    {
        tree.AllowDrop=edge.AllowDrop=true;
        const string format="MyLibrary.CollectionDrag";
        Point? start=null;
        void Drag(Control source,DragDropEffects effect){
            try{source.DoDragDrop(new DataObject(format,"MyLibrary"),effect);}
            finally{dragTracks=[];movingFolder=null;start=null;SetDropTarget(null);}
        }
        grid.BeforeMouseDown=e=>{
            var hit=grid.HitTest(e.X,e.Y);
            start=null;dragTracks=[];
            if(e.Button!=MouseButtons.Left || e.Clicks!=1 || hit.RowIndex<0 || hit.ColumnIndex<0 || ModifierKeys!=Keys.None)return;
            start=e.Location;
            var row=grid.Rows[hit.RowIndex];
            dragTracks=row.Selected ? grid.SelectedRows.Cast<DataGridViewRow>().Select(FilePath).ToArray() : [FilePath(row)];
        };
        grid.MouseUp+=(_,_)=>{if(start!=null){start=null;dragTracks=[];}};
        grid.MouseMove+=(_,e)=>{
            if(e.Button!=MouseButtons.Left || start is not Point p || cellInput!=null)return;
            var size=SystemInformation.DragSize;
            if(new Rectangle(p.X-size.Width/2,p.Y-size.Height/2,size.Width,size.Height).Contains(e.Location))return;
            start=null;StopHold();
            if(dragTracks.Length>1){
                var selected=dragTracks.ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach(DataGridViewRow row in grid.Rows)row.Selected=selected.Contains(FilePath(row));
            }
            if(dragTracks.Length>0)Drag(grid,DragDropEffects.Link);
        };
        tree.ItemDrag+=(_,e)=>{
            if(e.Button==MouseButtons.Left && e.Item is TreeNode {Tag:string key} node &&
                Scope(key) is (not null,"")){
                movingFolder=node;Drag(tree,DragDropEffects.Move);
            }
        };
        bool CanDrop(DragEventArgs e,TreeNode? node){
            if(e.Data?.GetDataPresent(format)!=true || node==null)return false;
            var target=CollectionId(node);
            if(movingFolder==null)return target.HasValue && dragTracks.Length>0;
            if(target==null && node!=tree.Nodes[0])return false;
            if(movingFolder.TreeView!=tree || movingFolder.Parent==node)return false;
            for(var ancestor=node;ancestor!=null;ancestor=ancestor.Parent)
                if(ancestor==movingFolder)return false;
            return true;
        }
        edge.DragEnter+=(_,e)=>{if(e.Data?.GetDataPresent(format)==true)RevealFolders();};
        TreeNode? hover=null;long since=0;
        TreeNode? RowAt(DragEventArgs e){
            var point=tree.PointToClient(new Point(e.X,e.Y));
            if(!tree.ClientRectangle.Contains(point))return null;
            for(var node=tree.TopNode;node!=null;node=node.NextVisibleNode){
                var bounds=node.Bounds;
                if(bounds.Top>point.Y)break;
                if(point.Y<bounds.Bottom)return node;
            }
            return null;
        }
        void Over(object? sender,DragEventArgs e){
            var node=RowAt(e);
            if(hover!=node){hover=node;since=Environment.TickCount64;}
            else if(Environment.TickCount64-since>600)node?.Expand();
            SetDropTarget(CanDrop(e,node) ? node : null);
            e.Effect=dropTarget==null?DragDropEffects.None:movingFolder!=null?DragDropEffects.Move:DragDropEffects.Link;
        }
        tree.DragEnter+=Over;tree.DragOver+=Over;
        tree.DragLeave+=(_,_)=>{hover=null;SetDropTarget(null);};
        tree.DragDrop+=(_,e)=>{
            hover=null;SetDropTarget(null);
            var node=RowAt(e);
            if(!CanDrop(e,node))return;
            var parent=CollectionId(node);
            TryCommand(()=>{
                if(movingFolder?.Tag is string key && Scope(key).Id is long id){
                    if(id<0)db.MoveCollection(-id,parent);
                    else db.MoveView(id,parent);
                    state.Folder=ViewKey(id);
                    BuildTree();tree.SelectedNode?.EnsureVisible();ReloadFolderView();
                }else if(parent is long dest){
                    db.CollectionFiles(dest,dragTracks,true);
                    status.Text=$"Länkade {dragTracks.Length} {(dragTracks.Length==1?"fil":"filer")} till {collections[dest].Name}.";
                    if(CollectionId(tree.SelectedNode)!=null)ScanCommitted(dragTracks,false);
                }
            });
        };
        Disposed+=(_,_)=>collectionMenu.Dispose();
    }
}
