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
                historyNotice=$"Mappen för ångerhistoriken finns inte:\n{state.UndoDirectory}\n\nHistoriken sparas i stället i datamappen.";
                state.UndoDirectory="";
            }
        }
        history=new UndoHistory(Path.Combine(folder,UndoHistory.FileName)){Days=state.UndoDays,Megabytes=state.UndoMegabytes};
        try{history.ImportGenres(db);history.Prune();}
        catch(Exception ex) when(ex is IOException or SqliteException){historyNotice=(historyNotice==null?"":historyNotice+"\n\n")+ex.Message;}
        ReadUndo();
    }

    void ShowHistoryNotice()
    {
        if(historyNotice==null)return;
        ShowMessage(historyNotice,"Ångerhistorik",icon:System.Windows.MessageBoxImage.Information);
        historyNotice=null;
    }

    // A failure to record never undoes the change itself; the status line tells the user.
    void Record(string kind,string title,IReadOnlyCollection<UndoItem> items)
    {
        if(items.Count==0)return;
        try{history.Record(kind,title,items);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SqliteException){SetStatus("Ångerhistoriken kunde inte sparas. "+ex.Message);}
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
    public string UndoLabel=>undoNext is {} step ? $"Ångra: {step.Title} (Ctrl+Z)" : "Inget att ångra";
    public string RedoLabel=>redoNext is {} step ? $"Gör om: {step.Title} (Ctrl+Y)" : "Inget att göra om";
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
        string verb=redo?"Gör om":"Ångra";
        UndoResult? result=null;
        writing=true;
        try{
            nint ownerHandle=OwnerHandle;
            Dialogs.BusyDialog.Run(ownerHandle,state.Dark,$"{verb}: {step.Title}",async ()=>{
                await Scan.Interrupt(true);
                result=await RunSta(()=>history.Run(db,step.Id,only,redo,path=>RecycleBin.Send(path,ownerHandle)));
            });
        }
        catch(Exception ex){ShowMessage($"{verb} avbröts. Ångerhistoriken kan visa fel läge för filer som hann ändras.\n\n{ex.Message}",verb);}
        finally{writing=false;}
        if(result!=null){
            foreach(var (from,to) in result.Folders)RebaseFolder(from,to);
            foreach(var (from,to) in result.Files)RebaseMovedRow(from,to);
            foreach(var tag in result.Tags)
                if(movedRows.TryGetValue(tag.NewPath,out var kept))kept[tag.Field]=redo?tag.After:tag.Before;
            if(result.Folders.Count>0)BuildTree();
            string message=$"{(redo?"Gjorde om":"Ångrade")}: {step.Title}";
            SetStatus(result.Issues.Count==0 ? message : $"{message}. {result.Issues.Count:N0} filer kunde inte {(redo?"göras om":"ångras")}.");
            if(result.Issues.Count>0 || result.Conflicts.Count>0)ShowIssues(verb,step.Title,result.Done,result.Issues,result.Conflicts);
        }
        RefreshUndo();
        Schedule();
        if(!closing)Scan.Start(false);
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
        string text=issues.Count>0?$"{issues.Count:N0} {(issues.Count==1?"fil":"filer")} kunde inte ändras.\n\n{issues[0].Source}\n{issues[0].Reason}":"";
        if(conflicts is {Count:>0}){
            if(text.Length>0)text+="\n\n";
            text+=$"Kopierade med nytt namn vid namnkrock: {conflicts.Count:N0}.\n{conflicts[0].Target}";
        }
        if(log==null){ShowMessage(text,action);return;}
        if(ShowMessage(text+$"\n\nDetaljer finns i loggen:\n{log}\n\nVill du öppna loggen i Anteckningar?",action,
            System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Information)==System.Windows.MessageBoxResult.Yes)OpenLog(log);
    }

    internal void ClearHistory()
    {
        if(!Confirm("Ta bort hela ångerhistoriken? Filerna ändras inte.","Töm historik"))return;
        history.Clear();
        RefreshUndo();
    }

    internal void RemoveStep(UndoStep step)
    {
        if(!Confirm($"Ta bort '{step.Title}' ur historiken? Filerna ändras inte.","Ta bort ur historiken"))return;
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
        string question=files.Length==1 ? $"Flytta filen till papperskorgen?\n\n{files[0]}" : $"Flytta {files.Length:N0} filer till papperskorgen?";
        if(state.ConfirmDelete && !Confirm(question,"Radera"))return;
        writing=true;
        try{
            var versions=files.Select(FileVersion.Read).ToArray();
            await Scan.Interrupt(true);
            var progress=Dialogs.RecycleProgress.Run(OwnerHandle,state.Dark,files,(index,ownerHandle)=>
                db.RecycleFile(files[index],versions[index],path=>RecycleBin.Send(path,ownerHandle)));
            var done=files.Take(progress.Completed).ToArray();
            Record(UndoItem.RecycleKind,RecycleTitle(done),done.Select((path,index)=>UndoItem.Recycled(path,versions[index].Size)).ToArray());
            if(done.Length>0)SetStatus($"Raderade {FileCount(done.Length)}. Ctrl+Z ångrar.");
            if(progress.Error is {} error)ShowMessage($"{progress.Completed:N0} av {files.Length:N0} filer flyttades.\n{error.Message}","Radera");
        }
        catch(Exception ex){ShowMessage(ex.Message,"Radera");}
        finally{
            writing=false;
            Schedule();
            if(!closing)Scan.Start(false);
        }
    }
}
