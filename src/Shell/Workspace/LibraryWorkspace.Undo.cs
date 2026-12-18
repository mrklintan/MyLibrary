using Microsoft.Data.Sqlite;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Undo;

namespace MyLibrary.Shell.Workspace;

// The undo history: recording each action, Ctrl+Z/Ctrl+Y, the history window and Radera in the main list.
partial class LibraryWorkspace
{
    UndoHistory history=null!;
    UndoStep? undoNext, redoNext;
    string? historyNotice;
    internal UndoHistory History=>history;
    string DataFolder=>Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
    internal string DefaultHistoryFolder=>DataFolder;

    // A chosen folder that is gone falls back to the data folder; Start tells the user.
    void OpenHistory()
    {
        string folder=DataFolder;
        if(state.UndoDirectory.Length>0){
            if(Directory.Exists(state.UndoDirectory))folder=state.UndoDirectory;
            else{
                historyNotice=UiText.Format("HistoryFolderMissing",state.UndoDirectory);
                state.UndoDirectory="";
            }
        }
        history=new UndoHistory(Path.Combine(folder,UndoHistory.FileName)){Days=state.UndoDays,Megabytes=state.UndoMegabytes};
        try{history.ImportGenres(db);history.Prune();}
        catch(Exception ex) when(ex is IOException or SqliteException){historyNotice=(historyNotice==null?"":historyNotice+"\n\n")+UiLabels.Diagnostic(ex.Message);}
        ReadUndo();
    }

    void ShowHistoryNotice()
    {
        if(historyNotice==null)return;
        ShowMessage(historyNotice,UiText.Current["UndoHistory"],icon:System.Windows.MessageBoxImage.Information);
        historyNotice=null;
    }

    // A failure to record never undoes the change itself; the status line tells the user.
    void Record(string kind,string title,IReadOnlyCollection<UndoItem> items)
    {
        if(items.Count==0)return;
        try{history.Record(kind,title,items);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SqliteException){SetStatus(UiText.Current["CouldNotSaveUndoHistory"]+UiLabels.Diagnostic(ex.Message));}
        RefreshUndo();
    }

    void ReadUndo()
    {
        try{undoNext=history.Next(false);redoNext=history.Next(true);}
        catch(SqliteException){undoNext=redoNext=null;}
    }
    internal void RefreshUndo(){ReadUndo();CommandsChanged?.Invoke();HistoryChanged?.Invoke();}
    internal event Action? HistoryChanged;

    public bool CanUndo=>undoNext!=null && !writing && !renaming;
    public bool CanRedo=>redoNext!=null && !writing && !renaming;
    // Persisted step titles are part of the existing history and must not be rewritten.
    internal static string HistoryTitle(UndoStep step)
    {
        if(UiText.Current.CultureName=="sv-SE")return step.Title;
        var action=step.Kind switch {
            UndoItem.TagKind=>UiText.Current["HistoryTags"],
            UndoItem.MoveKind=>UiText.Current[step.Title.StartsWith("Döpte om",StringComparison.Ordinal)?"HistoryRename":"HistoryMove"],
            UndoItem.FolderKind=>UiText.Current["HistoryFolder"],
            UndoItem.CopyKind=>UiText.Current["HistoryCopies"],
            UndoItem.RecycleKind=>UiText.Current["HistoryRecycle"],
            "genre"=>UiText.Current["HistoryGenres"],
            _=>step.Title
        };
        return action+" · "+step.Created.ToString("g",UiText.DisplayCulture);
    }

    public string UndoLabel=>undoNext is {} step ? UiText.Format("UndoAction",HistoryTitle(step)) : UiText.Current["NothingToUndo"];
    public string RedoLabel=>redoNext is {} step ? UiText.Format("RedoAction",HistoryTitle(step)) : UiText.Current["NothingToRedo"];
    public void Undo()=>RunStep(undoNext,null,false);
    public void Redo()=>RunStep(redoNext,null,true);

    static string FileTitle(string path)=>$"'{path}'";
    static string CellTitle(UndoItem item)=>item.Kind==UndoItem.TagKind ? UndoHistory.TagTitle(item.Field,[item])
        : string.Equals(Path.GetDirectoryName(item.OldPath),Path.GetDirectoryName(item.NewPath),StringComparison.OrdinalIgnoreCase)
            ? $"Döpte om fil {FileTitle(item.OldPath)} till '{Path.GetFileName(item.NewPath)}'"
            : $"Flyttade {FileTitle(item.OldPath)} till '{Path.GetDirectoryName(item.NewPath)}'";
    internal static string RecycleTitle(IReadOnlyList<string> paths)=>paths.Count==1
        ? $"Flyttade {FileTitle(paths[0])} till papperskorgen" : $"Flyttade {paths.Count:N0} filer till papperskorgen";

    /// <summary>Undoes or redoes a step, or only the chosen items. Files that fail are logged and the rest continue.</summary>
    internal void RunStep(UndoStep? step,IReadOnlyCollection<long>? only,bool redo)
    {
        if(step==null || writing || renaming || closing)return;
        CloseCellEditor();
        string verb=redo?UiText.Current["Redo"]:UiText.Current["Undo"];
        UndoResult? result=null;
        writing=true;
        try{
            nint ownerHandle=OwnerHandle;
            Dialogs.BusyDialog.Run(ownerHandle,state.Dark,$"{verb}: {HistoryTitle(step)}",async ()=>{
                await Scan.Interrupt(true);
                result=await RunSta(()=>history.Run(db,step.Id,only,redo,path=>RecycleBin.Send(path,ownerHandle)));
            });
        }
        catch(Exception ex){ShowMessage(UiText.Format("HistoryInterrupted",verb,UiLabels.Diagnostic(ex.Message)),verb);}
        finally{writing=false;}
        if(result!=null){
            foreach(var (from,to) in result.Folders)RebaseFolder(from,to);
            foreach(var (from,to) in result.Files)RebaseMovedRow(from,to);
            foreach(var tag in result.Tags)
                if(tag.Memberships!=null)RefreshBatchRow(tag.NewPath);
                else if(movedRows.TryGetValue(tag.NewPath,out var kept))kept[tag.Field]=redo?tag.After:tag.Before;
            if(result.Folders.Count>0 || step.Kind==UndoItem.RecycleKind)BuildTree();
            string message=$"{(redo?UiText.Current["Redid"]:UiText.Current["Undid"])}: {HistoryTitle(step)}";
            SetStatus(result.Issues.Count==0 ? message : UiText.Format(redo?"RedoFailures":"UndoFailures",message,result.Issues.Count));
            if(result.Issues.Count>0 || result.Conflicts.Count>0)ShowIssues(redo?"Gör om":"Ångra",step.Title,result.Done,result.Issues,result.Conflicts);
        }
        RefreshUndo();
        Schedule();
        if(!closing)Scan.Start(false);
    }

    void RefreshBatchRow(string path)
    {
        if(!movedRows.TryGetValue(path,out var kept))return;
        var file=BatchTags.ReadOne(path);
        if(file.Skip!=BatchSkip.None)return;
        foreach(var (_,name) in MyLibrary.TagFileNames.TagFields.Tags)
            if(kept.Table.Columns.Contains(name))kept[name]=file.Values.GetValueOrDefault(new(name))?.Text??"";
    }

    // Recycle Bin operations need a single-threaded apartment.
    static Task<T> RunSta<T>(Func<T> work)
    {
        var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{try{done.SetResult(work());}catch(Exception ex){done.SetException(ex);}}){IsBackground=true,Name="MyLibrary ångra"};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    // The same log and Notepad offer as an export.
    void ShowIssues(string action,string destination,int done,IReadOnlyList<FileIssue> issues,IReadOnlyList<CopyConflict>? conflicts=null)
    {
        string? log=null;
        try{log=IssueLog.Write(DataFolder,action,destination,done,issues,conflicts);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){/* The summary is shown without a log. */}
        string text=issues.Count switch {
            0=>"",
            1=>UiText.Format("ChangeFailure",issues[0].Source,UiLabels.TemplateMessage(issues[0].Reason)),
            _=>UiText.Format("ChangeFailures",issues.Count,issues[0].Source,UiLabels.TemplateMessage(issues[0].Reason))
        };
        if(conflicts is {Count:>0}){
            if(text.Length>0)text+="\n\n";
            text+=UiText.Format("CopyConflicts",conflicts.Count,conflicts[0].Target).TrimStart();
        }
        action=UiLabels.Label(action);
        if(log==null){ShowMessage(text,action);return;}
        if(ShowMessage(text+UiText.Format("LogPrompt",log),action,
            System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Information)==System.Windows.MessageBoxResult.Yes)OpenLog(log);
    }

    internal void ClearHistory()
    {
        if(!Confirm(UiText.Current["ClearAllUndoHistoryFilesWillStayUnchange"],UiText.Current["ClearHistory"]))return;
        history.Clear();
        RefreshUndo();
    }

    internal void RemoveStep(UndoStep step)
    {
        if(!Confirm(UiText.Format("RemoveHistoryStep",HistoryTitle(step)),UiText.Current["RemoveFromHistory"]))return;
        history.Remove(step.Id);
        RefreshUndo();
    }

    internal void MoveHistory(string folder)
    {
        history.Move(folder);
        state.UndoDirectory=string.Equals(Path.GetFullPath(folder).TrimEnd('\\'),DataFolder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase) ? "" : Path.GetFullPath(folder);
        state.Save(settingsPath);
    }

    internal void SetHistoryLimits(int days,int megabytes)
    {
        state.UndoDays=history.Days=days;
        state.UndoMegabytes=history.Megabytes=megabytes;
        history.Prune();
        RefreshUndo();
    }

    internal void ShowHistory()
    {
        if(shellWindows.OfType<Dialogs.HistoryWindow>().FirstOrDefault() is {} open){open.Activate();return;}
        ShowWorkspaceWindow(new Dialogs.HistoryWindow(this,state.Dark));
    }

    async void RecycleFiles(string[] files)
    {
        if(files.Length==0 || writing || renaming || closing)return;
        string question=files.Length==1 ? UiText.Format("AskDeleteFile",files[0]) : UiText.Format("AskDeleteFiles",files.Length);
        if(state.ConfirmDelete && !Confirm(question,UiText.Current["Delete"]))return;
        writing=true;
        try{
            var versions=files.Select(FileVersion.Read).ToArray();
            var memberships=new string[files.Length];
            await Scan.Interrupt(true);
            var progress=Dialogs.RecycleProgress.Run(OwnerHandle,state.Dark,files,(index,ownerHandle)=>
                memberships[index]=db.RecycleFile(files[index],versions[index],path=>RecycleBin.Send(path,ownerHandle)));
            var done=files.Take(progress.Completed).ToArray();
            Record(UndoItem.RecycleKind,RecycleTitle(done),done.Select((path,index)=>UndoItem.Recycled(path,versions[index].Size,memberships[index])).ToArray());
            if(done.Length>0)SetStatus(UiText.Format("DeletedCount",FileCount(done.Length)));
            if(progress.Error is {} error)ShowMessage(UiText.Format("MoveFailure",progress.Completed,files.Length,UiLabels.Diagnostic(error.Message)),UiText.Current["Delete"]);
        }
        catch(Exception ex){ShowMessage(UiLabels.Diagnostic(ex.Message),UiText.Current["Delete"]);}
        finally{
            writing=false;
            Schedule();
            if(!closing)Scan.Start(false);
        }
    }
}
