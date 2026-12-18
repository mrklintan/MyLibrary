using System.Data;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.TagFileNames;
using MyLibrary.Undo;

namespace MyLibrary.Shell.Workspace;

// Döp om filer från taggar and Läs taggar från filnamn on the selected files. Each run is one undo step.
partial class LibraryWorkspace
{
    IReadOnlySet<string>? keepSelection;

    // A run interrupts the scan like any other file change, so a running scan does not disable the commands.
    public bool CanChangeFiles=>list.List.SelectedItems.Count>0 && !writing && !renaming && !closing;

    string[] SelectedFiles()=>list.SelectedRows.Select(FilePath).ToArray();

    // The rows in the list's visible order, which numbers Nr; Spellista is the open playlist's name.
    (DataRow[] Rows,string? Playlist) TagRows(string[] files)
    {
        var wanted=files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (list.Rows.Where(row=>wanted.Contains(FilePath(row))).Select(row=>row.Row).ToArray(),gridShowsPlaylist?selected?.Text:null);
    }

    void BatchEdit(string[] files)
    {
        if(writing || renaming || closing)return;
        CloseCellEditor();
        var paths=TagRows(files).Rows.Select(r=>(string)r["Sökväg"]).ToArray();
        if(paths.Length==0)return;
        var accepted=Dialogs.BatchEditWindow.Run(OwnerHandle,state,settingsPath,paths);
        if(accepted==null)return;
        var (plan,skipped)=accepted.Value;
        string title=UiText.Current["BatchTitle"];
        BatchResult result=new([],[]);
        writing=true;
        try{
            Dialogs.BusyDialog.Run(OwnerHandle,state.Dark,title,async progress=>{
                await Scan.Interrupt(true);
                var count=new Progress<BatchProgress>(p=>progress.Report(UiText.Format("TagProgress",p.Completed,p.Total)));
                result=await Task.Run(()=>db.WriteBatch(plan,progress:count,history:history));
            });
        }
        catch(Exception ex){if(!closing)ShowMessage(UiLabels.Diagnostic(ex.Message),title);}
        finally{writing=false;RefreshUndo();}
        foreach(string path in result.Saved)RefreshBatchRow(path);
        var issues=skipped.Select(f=>new FileIssue(f.Path,UiText.Current[f.Skip switch{
                BatchSkip.Wave=>"WAVFilesHaveNoWritableTags",BatchSkip.Missing=>"FileNotFound",
                BatchSkip.ReadOnly=>"TheFileIsReadOnly",BatchSkip.Changed=>"IssueFileChanged",_=>"BatchUnreadable"}]))
            .Concat(result.Failures.Select(f=>new FileIssue(f.Path,UiLabels.Diagnostic(f.Reason)))).ToList();
        string status=UiText.Format("BatchDone",result.Saved.Count,plan.Unchanged,issues.Count);
        if(result.Saved.Count>0)status+=UiText.Current["PressCtrlZToUndo"];
        Finish(paths,status,title,title,result.Saved.Count,issues);
    }

    void RenameFromTag(string[] files)
    {
        string action=UiText.Current["RenameFilesFromTagsText"];
        if(writing || renaming || closing)return;
        CloseCellEditor();
        var (rows,playlist)=TagRows(files);
        if(rows.Length==0)return;
        db.PrepareTrackWidths(rows[0].Table,gridShowsPlaylist?CollectionId(selected):null);
        if(Dialogs.TagFileNameWindow.Run(OwnerHandle,state.Dark,rows,playlist,state.RenameTemplate,false,state,()=>state.Save(settingsPath)) is not {} accepted)return;
        var template=accepted.Template;
        state.RenameTemplate=template.Format();state.Save(settingsPath);
        var copy=rows[0].Table.Clone();
        var kept=rows.ToDictionary(row=>(string)row["Sökväg"],row=>copy.Rows.Add(row.ItemArray),StringComparer.OrdinalIgnoreCase);
        var created=new List<string>();
        IReadOnlyList<TagFileResult> results=[];
        renaming=true;
        try{
            Dialogs.BusyDialog.Run(OwnerHandle,state.Dark,action,async progress=>{
                await Scan.Interrupt(true);
                var plans=(await Task.Run(()=>TagFileTargets.PlanRename(rows,playlist,template)))
                    .Where(plan=>!plan.Notes.Contains(TagFileTargets.Unchanged)).ToList();
                var count=new Progress<int>(done=>progress.Report(UiText.Format("RenameProgress",done,plans.Count)));
                results=await Task.Run(()=>TagToFile.Rename(plans,new LibraryRenamer(db,null,created),count));
            });
        }
        catch(Exception ex){if(!closing)ShowMessage(UiLabels.Diagnostic(ex.Message),action);}
        finally{renaming=false;}
        var moved=results.Where(result=>result.Target!=null && result.Target!=result.Source.Path).ToList();
        string title=$"Döpte om {HistoryFileCount(moved.Count)}";
        Record(UndoItem.MoveKind,title,[..created.Select(UndoItem.Dir),
            ..moved.Select(result=>UndoItem.Move(result.Source.Path,result.Target!,FileVersion.Read(result.Target!)))]);
        foreach(var result in moved)KeepMovedRow(kept[result.Source.Path],result.Target!);
        var renamed=moved.ToDictionary(result=>result.Source.Path,result=>result.Target!,StringComparer.OrdinalIgnoreCase);
        Finish(files.Select(path=>renamed.GetValueOrDefault(path,path)),moved.Count>0?UiText.Format("RenamedCount",FileCount(moved.Count))+UiText.Current["PressCtrlZToUndo"]:null,"Döp om filer från taggar",title,moved.Count,
            results.Where(result=>result.Error!=null).Select(result=>new FileIssue(result.Source.Path,result.Error!)).ToList());
    }

    void ImportFromName(string[] files)
    {
        string action=UiText.Current["ReadTagsFromFileNamesText"];
        if(writing || renaming || closing)return;
        CloseCellEditor();
        var (rows,_)=TagRows(files);
        if(rows.Length==0 || Dialogs.TagFileNameWindow.Run(OwnerHandle,state.Dark,rows,null,state.ImportTemplate,true,state,()=>state.Save(settingsPath)) is not {} accepted)return;
        state.ImportTemplate=accepted.Template.Format();state.Save(settingsPath);
        var plans=accepted.Imports;
        if(plans.Count==0){
            SetStatus(UiText.Current["ImportNoWrites"]);
            return;
        }
        var edits=new List<Library.TagEdit>();
        IReadOnlyList<FileTagResult> results=[];
        writing=true;
        try{
            Dialogs.BusyDialog.Run(OwnerHandle,state.Dark,action,async progress=>{
                await Scan.Interrupt(true);
                var count=new Progress<int>(done=>progress.Report(UiText.Format("TagProgress",done,plans.Count)));
                results=await Task.Run(()=>TagFileTargets.Import(db,plans,edits.Add,count));
            });
        }
        catch(Exception ex){if(!closing)ShowMessage(UiLabels.Diagnostic(ex.Message),action);}
        finally{writing=false;}
        int changed=edits.Select(edit=>edit.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        string title=$"Skrev taggar från filnamn i {HistoryFileCount(changed)}";
        Record(UndoItem.TagKind,title,edits.Select(edit=>UndoItem.Tag(edit.Path,edit.Field,edit.Before,edit.After,edit.Version)).ToArray());
        foreach(var edit in edits)
            if(movedRows.TryGetValue(edit.Path,out var row))row[edit.Field]=edit.After;
        Finish(files,changed>0?UiText.Format("ImportedCount",FileCount(changed))+UiText.Current["PressCtrlZToUndo"]:null,"Läs taggar från filnamn",title,changed,
            results.SelectMany(result=>result.Errors.Select(error=>new FileIssue(result.Source.Path,error))).ToList());
    }

    // The files stay selected after the reload; skipped and failed files go to the log.
    void Finish(IEnumerable<string> paths,string? status,string action,string title,int done,IReadOnlyList<FileIssue> issues)
    {
        keepSelection=paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(status!=null)SetStatus(status);
        if(issues.Count>0)ShowIssues(action,title,done,issues);
        Schedule();
        if(!closing)Scan.Start(false);
    }
}
