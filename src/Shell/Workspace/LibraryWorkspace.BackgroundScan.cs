using System.Data;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    void QueueSelectedFolder(bool force=false)
    {
        var node=selected;
        if(node?.Key is not {Length:>0} path || Scope(path).Id.HasValue || (!force && node.Parent==root)) return;
        // LoadRows starts this job after binding the cached result for the latest selection.
        Scan.Queue(Scope(path).Dir,state.Recursive,force);
    }

    void HandleScanCommand()
    {
        if(!writing && !renaming && !state.ScanPaused && !Scan.Running && movedRows.Count>0)ReloadFolderView();
        Scan.Toggle();
    }
    readonly HashSet<string> pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    bool fullReloadPending=true;

    public void SetBackgroundScan(bool enabled)
    {
        if(state.BackgroundScan==enabled)return;
        state.BackgroundScan=enabled;
        if(enabled){ReloadFolderView();QueueSelectedFolder();}
        else Scan.StopBackground();
        CommandsChanged?.Invoke();
    }

    void ScanCommitted(IReadOnlyCollection<string> paths,bool foldersChanged)
    {
        if (closing) return;
        if (foldersChanged)
        {
            string selected=state.Folder;
            BuildTree();
            if (selected!=state.Folder) ReloadFolderView();
        }
        if (paths.Count==0) return;
        pendingPaths.UnionWith(paths);
        QueueRefresh();
    }

    void ApplyScanRows(DataTable matches,string[] paths)
    {
        var current=list.Table!;
        matches.PrimaryKey=[matches.Columns["Sökväg"]!];
        foreach (var path in paths)
        {
            var existing=current.Rows.Find(path);
            var updated=matches.Rows.Find(path);
            if (updated==null)
            {
                if (existing!=null && !movedRows.ContainsKey(path)) current.Rows.Remove(existing);
                continue;
            }
            if (existing==null) { current.Rows.Add(updated.ItemArray); continue; }
            bool editing=false;
            foreach (DataColumn col in current.Columns)
            {
                if (col.Expression!="" || Equals(existing[col],updated[col.ColumnName])) continue;
                if (!editing) { existing.BeginEdit(); editing=true; }
                existing[col]=updated[col.ColumnName];
            }
            if (editing) existing.EndEdit();
        }
        countText=FileCount(current.Rows.Count);
    }
}
