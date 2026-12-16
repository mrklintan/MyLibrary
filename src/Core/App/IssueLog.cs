using System.Text;

namespace MyLibrary.App;

/// <summary>A file that was skipped or failed, with the planned target when there was one.</summary>
public sealed record FileIssue(string Source,string Reason,string? Target=null);

public sealed record CopyConflict(string Source,string Target);

/// <summary>Writes skipped files, failures and resolved name conflicts for one run to a text file under the data folder's Loggar.</summary>
public static class IssueLog
{
    public const string FolderName="Loggar";

    /// <summary>The log's path, or null when the run had no issues and nothing was written.</summary>
    public static string? Write(string dataFolder,string action,string destination,int done,IReadOnlyList<FileIssue> issues,IReadOnlyList<CopyConflict>? conflicts=null)
    {
        if(issues.Count==0 && conflicts is not {Count:>0})return null;
        var now=DateTime.Now;
        string folder=Directory.CreateDirectory(Path.Combine(dataFolder,FolderName)).FullName;
        var lines=new List<string>{$"Tid: {now:yyyy-MM-dd HH:mm:ss}",$"Åtgärd: {action}",$"Mål: {destination}",
            $"Klara: {done}",$"Överhoppade eller misslyckade: {issues.Count}",""};
        foreach(var issue in issues){
            lines.Add(issue.Source);
            lines.Add("  Orsak: "+issue.Reason);
            if(issue.Target!=null)lines.Add("  Planerat mål: "+issue.Target);
            lines.Add("");
        }
        if(conflicts is {Count:>0}){
            lines.Add($"Kopierade med nytt namn vid namnkrock: {conflicts.Count}");
            foreach(var copy in conflicts){
                lines.Add(copy.Source);
                lines.Add("  Kopierad till: "+copy.Target);
                lines.Add("");
            }
        }
        for(int attempt=0;;attempt++){
            string path=Path.Combine(folder,$"{now:yyyy-MM-dd_HHmmss_fff}{(attempt==0?"":$" ({attempt+1})")}.txt");
            try{
                using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(true));
                foreach(string line in lines)writer.WriteLine(line);
                return path;
            }catch(IOException) when(File.Exists(path)){}
        }
    }

    /// <summary>Deletes logs older than the given number of days. Files that cannot be deleted are left for the next start.</summary>
    public static int Cleanup(string dataFolder,int days,DateTime? now=null)
    {
        var folder=new DirectoryInfo(Path.Combine(dataFolder,FolderName));
        if(days<1 || !folder.Exists)return 0;
        var limit=(now??DateTime.Now).AddDays(-days);
        int removed=0;
        foreach(var file in folder.EnumerateFiles("*.txt").Where(file=>file.LastWriteTime<limit).ToArray()){
            try{file.Delete();removed++;}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        }
        return removed;
    }
}
