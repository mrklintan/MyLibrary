using System.Data;

namespace MyLibrary.UI;

public partial class Desk
{
    readonly Button scanCommand=new(){AutoSize=true,Height=33,FlatStyle=FlatStyle.Flat};
    MyLibrary.Scanning.ScanCheckpoint? resumeCheckpoint;
    volatile bool saveInterruptedPass;
    string CheckpointPath=>settingsPath+".scan";

    // Only the UI thread changes the order. The running job keeps its place until commit or preemption.
    sealed class FolderJob(string path,bool recursive)
    {
        public string Path {get;}=path;
        public bool Recursive {get;}=recursive;
        public MyLibrary.Scanning.ScanCheckpoint? Checkpoint {get;set;}
    }
    readonly List<FolderJob> folderJobs=[];
    FolderJob? activeFolder;
    MyLibrary.Scanning.ScanCheckpoint? deferredFull;
    bool deferCurrentFull;

    void QueueSelectedFolder(bool force=false)
    {
        var node=tree.SelectedNode;
        if(state.ScanPaused || closing || (!force && !state.BackgroundScan) || node?.Tag is not string path ||
           path.Length==0 || Scope(path).Id.HasValue || (!force && node.Parent==tree.Nodes[0])) return;
        path=Scope(path).Dir;
        var existing=folderJobs.FirstOrDefault(j=>StringComparer.OrdinalIgnoreCase.Equals(j.Path,path));
        if(existing!=null) folderJobs.Remove(existing);
        var job=existing!=null && existing.Recursive==recursive.Checked && !force ? existing : new FolderJob(path,recursive.Checked);
        folderJobs.Insert(0,job);
        if(folderJobs.Count>11)folderJobs.RemoveAt(11);
        if(scanning && job!=activeFolder) {
            deferCurrentFull=manualScan && !restartManual;
            scanPass?.Cancel();
        }
        // LoadRows starts this job after binding the cached result for the latest selection.
    }

    void UpdateScanCommand()
    {
        scanCommand.Text=state.ScanPaused?"Återuppta skanning":scanning?"Pausa skanning":"⟳  Skanna nu";
        scanCommand.Enabled=!(scanning && state.ScanPaused);
    }

    void SaveInterruptedPass(MyLibrary.Scanning.ScanCheckpoint checkpoint)
    {
        if(!saveInterruptedPass)return;
        File.WriteAllText(CheckpointPath+".tmp",System.Text.Json.JsonSerializer.Serialize(checkpoint));
        File.Move(CheckpointPath+".tmp",CheckpointPath,true);
    }

    void ClearScanPause()
    {
        saveInterruptedPass=false; resumeCheckpoint=null;
        if(state.ScanPaused){state.ScanPaused=false; state.Save(settingsPath);}
        File.Delete(CheckpointPath);
        UpdateScanCommand();
    }

    void HandleScanCommand()
    {
        if(writing || renaming)return;
        if(state.ScanPaused){
            if(scanning)return;
            var saved=File.Exists(CheckpointPath)?System.Text.Json.JsonSerializer.Deserialize<MyLibrary.Scanning.ScanCheckpoint>(File.ReadAllText(CheckpointPath)):null;
            if(saved is {Folder:null}){
                var known=saved.Pending.Concat(saved.Visited).ToHashSet(StringComparer.OrdinalIgnoreCase);
                saved=saved with {Pending=saved.Pending.Concat(db.Paths("roots").Where(r=>!known.Contains(r))).ToArray()};
            }
            ClearScanPause(); resumeCheckpoint=saved;
            StartScan(true,true); return;
        }
        if(scanning){
            saveInterruptedPass=true; state.ScanPaused=true; state.Save(settingsPath);
            restart=restartManual=false; scanPass?.Cancel(); UpdateScanCommand(); return;
        }
        if(movedRows.Count>0)ReloadFolderView();
        StartScan(true,true);
    }

    readonly HashSet<string> pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    bool fullReloadPending=true, manualScan, restartManual;

    void InstallBackgroundScan(Control ribbon)
    {
        var enabled=new CheckBox { Text="Bakgrundsskanning", AutoSize=true, Checked=state.BackgroundScan, Margin=new(12,8,4,0) };
        ribbon.Controls.Add(enabled);
        enabled.CheckedChanged+=(_,_)=>{
            state.BackgroundScan=enabled.Checked;
            if (enabled.Checked) { ReloadFolderView(); QueueSelectedFolder(); }
            else {
                folderJobs.Clear();
                if (scanning && !manualScan && !restartManual) scanPass?.Cancel();
            }
        };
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
        var current=(DataTable)grid.DataSource!;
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
                if (Equals(existing[col],updated[col.ColumnName])) continue;
                if (!editing) { existing.BeginEdit(); editing=true; }
                existing[col]=updated[col.ColumnName];
            }
            if (editing) existing.EndEdit();
        }
        count.Text=$"{current.Rows.Count:N0} filer";
    }
}
