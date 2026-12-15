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

    void RenameFromTag(string[] files)
    {
        const string action="Döp om filer från taggar";
        if(writing || renaming || closing)return;
        CloseCellEditor();
        var (rows,playlist)=TagRows(files);
        if(rows.Length==0 || Dialogs.TagFileNameWindow.Run(OwnerHandle,state.Dark,rows,playlist,state.RenameTemplate,false) is not {} template)return;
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
                var count=new Progress<int>(done=>progress.Report($"Döper om {done:N0} av {plans.Count:N0}…"));
                results=await Task.Run(()=>TagToFile.Rename(plans,new LibraryRenamer(db,null,created),count));
            });
        }
        catch(Exception ex){if(!closing)ShowMessage(ex.Message,action);}
        finally{renaming=false;}
        var moved=results.Where(result=>result.Target!=null && result.Target!=result.Source.Path).ToList();
        string title=$"Döpte om {FileCount(moved.Count)}";
        Record(UndoItem.MoveKind,title,[..created.Select(UndoItem.Dir),
            ..moved.Select(result=>UndoItem.Move(result.Source.Path,result.Target!,FileVersion.Read(result.Target!)))]);
        foreach(var result in moved)KeepMovedRow(kept[result.Source.Path],result.Target!);
        var renamed=moved.ToDictionary(result=>result.Source.Path,result=>result.Target!,StringComparer.OrdinalIgnoreCase);
        Finish(files.Select(path=>renamed.GetValueOrDefault(path,path)),moved.Count>0?title+". Ctrl+Z ångrar.":null,action,title,moved.Count,
            results.Where(result=>result.Error!=null).Select(result=>new FileIssue(result.Source.Path,result.Error!)).ToList());
    }

    void ImportFromName(string[] files)
    {
        const string action="Läs taggar från filnamn";
        if(writing || renaming || closing)return;
        CloseCellEditor();
        var (rows,_)=TagRows(files);
        if(rows.Length==0 || Dialogs.TagFileNameWindow.Run(OwnerHandle,state.Dark,rows,null,state.ImportTemplate,true) is not {} template)return;
        state.ImportTemplate=template.Format();state.Save(settingsPath);
        var edits=new List<Library.TagEdit>();
        IReadOnlyList<FileTagResult> results=[];
        writing=true;
        try{
            Dialogs.BusyDialog.Run(OwnerHandle,state.Dark,action,async progress=>{
                await Scan.Interrupt(true);
                var plans=(await Task.Run(()=>TagFileTargets.PlanImport(rows,template))).Where(plan=>plan.Changes || plan.Error!=null).ToList();
                var count=new Progress<int>(done=>progress.Report($"Skriver taggar {done:N0} av {plans.Count:N0}…"));
                results=await Task.Run(()=>TagFileTargets.Import(db,plans,edits.Add,count));
            });
        }
        catch(Exception ex){if(!closing)ShowMessage(ex.Message,action);}
        finally{writing=false;}
        int changed=edits.Select(edit=>edit.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        string title=$"Skrev taggar från filnamn i {FileCount(changed)}";
        Record(UndoItem.TagKind,title,edits.Select(edit=>UndoItem.Tag(edit.Path,edit.Field,edit.Before,edit.After,edit.Version)).ToArray());
        foreach(var edit in edits)
            if(movedRows.TryGetValue(edit.Path,out var row))row[edit.Field]=edit.After;
        Finish(files,changed>0?title+". Ctrl+Z ångrar.":null,action,title,changed,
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
