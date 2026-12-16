using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Undo;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    MenuEntry ExportMenu(long id,string name,bool saved)=>new("Exportera",Ui.SymbolRegular.ArrowExportLtr24,null,Children:[
        Entry("M3U-spellista…",Ui.SymbolRegular.TextBulletListLtr24,()=>ExportLibrary(id,name,saved,ExportFormat.M3u)),
        Entry("CSV med taggar…",Ui.SymbolRegular.Table24,()=>ExportLibrary(id,name,saved,ExportFormat.Csv)),
        Entry("Kopiera till mapp…",Ui.SymbolRegular.FolderArrowRight24,()=>ExportLibrary(id,name,saved,ExportFormat.Copy))]);
    void ExportLibrary(long id,string name,bool saved,ExportFormat format)
    {
        if(format==ExportFormat.Copy){CopyToFolder(id,name,saved);return;}
        string ext=format==ExportFormat.M3u?"m3u":"csv";
        string safe=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
        var picker=new Microsoft.Win32.SaveFileDialog{Filter=$"{ext.ToUpperInvariant()} (*.{ext})|*.{ext}",DefaultExt=ext,
            FileName=safe+"."+ext,OverwritePrompt=true};
        if(!ShowPicker(picker))return;
        string destination=picker.FileName;
        if(RunExport(name,()=>exporter.Run(id,saved,format,destination)) is {} result && ShowExportResult(result,format,destination))
            OpenInQuickPlay(destination);
    }

    // Without Döp om filer the copy runs as before with the original names; with it the template names the copies.
    void CopyToFolder(long id,string name,bool saved)
    {
        var (rows,playlist)=exporter.Rows(id,saved);
        string? listName=playlist?name:null;
        if(Dialogs.CopyToFolderWindow.Run(OwnerHandle,state.Dark,rows,listName,state.CopyTemplate) is not var (destination,template))return;
        var result=RunExport(name,()=>template==null?exporter.Run(id,saved,ExportFormat.Copy,destination)
            :exporter.CopyNamed(rows,listName,template,destination));
        if(template!=null){state.CopyTemplate=template.Format();state.Save(settingsPath);}
        if(result==null)return;
        Record(UndoItem.CopyKind,$"Kopierade {FileCount(result.Copies.Count)} till '{destination}'",
            [..result.Folders.Select(UndoItem.Dir),..result.Copies.Select(UndoItem.Copy)]);
        ShowExportResult(result,ExportFormat.Copy,destination);
    }

    LibraryExport.Result? RunExport(string name,Func<LibraryExport.Result> export)
    {
        LibraryExport.Result? result=null;
        try{Dialogs.BusyDialog.Run(OwnerHandle,state.Dark,"Exporterar "+name,async ()=>result=await Task.Run(export));}
        catch(Exception ex){throw new IOException("Exporten misslyckades. "+ex.Message,ex);}
        return result;
    }

    /// <summary>Opens a log file; Checks replaces it so no editor starts during tests.</summary>
    internal Action<string> OpenLog { get; set; } = path=>{
        var info=new System.Diagnostics.ProcessStartInfo("notepad.exe"){UseShellExecute=false};
        info.ArgumentList.Add(path);System.Diagnostics.Process.Start(info)?.Dispose();
    };

    // The same log lists skipped files and successful copies with a new name.
    bool ShowExportResult(LibraryExport.Result result,ExportFormat format,string destination)
    {
        string message=$"Exporterade {result.Exported:N0} {(result.Exported==1?"fil":"filer")} till {destination}.";
        SetStatus(message);
        string action=format switch{ExportFormat.M3u=>"M3U-export",ExportFormat.Csv=>"CSV-export",_=>"Kopiera till mapp"};
        string? log=null;
        try{log=IssueLog.Write(DataFolder,action,destination,result.Exported,result.Issues,result.Conflicts);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){/* The export is done; the summary is shown without a log. */}
        string details=message;
        if(result.Skipped>0)details+=$"\n{result.Skipped:N0} överhoppade.";
        if(result.Conflicts.Count>0)details+=$"\nKopierade med nytt namn vid namnkrock: {result.Conflicts.Count:N0}.\n{result.Conflicts[0].Target}";
        if(result.FirstIssue!=null)details+=$"\n\n{result.FirstIssue}";
        if(log!=null){
            if(ShowMessage(details+$"\n\nDetaljer finns i loggen:\n{log}\n\nVill du öppna loggen i Anteckningar?","Export",
                System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Information)==System.Windows.MessageBoxResult.Yes)OpenLog(log);
            details=message;
        }
        if(format==ExportFormat.M3u)
            return ShowMessage(details+"\n\nVill du öppna spellistan i QuickPlay?","M3U-export klar",
                System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Question)==System.Windows.MessageBoxResult.Yes;
        if(log==null && (result.FirstIssue!=null || result.Conflicts.Count>0))ShowMessage(details,"Export",icon:System.Windows.MessageBoxImage.Information);
        return false;
    }
}
