using System.Data;
using System.Globalization;
using System.Text;
using MyLibrary.Data;
using MyLibrary.TagFileNames;

namespace MyLibrary.App;

public enum ExportFormat { M3u, Csv, Copy }

public sealed class LibraryExport(ILibrary library) : ILibraryExport
{
    /// <summary>Issues lists every skipped or failed file; Note tells about a name that had to change on disk. Copies and
    /// Folders list what Kopiera till mapp created, folders outermost first, so the run can be undone.</summary>
    public sealed record Result(int Exported,int Skipped,IReadOnlyList<FileIssue> Issues,string? Note=null)
    {
        public string? FirstIssue=>Issues.Count>0?Issues[0].Source+Environment.NewLine+Issues[0].Reason:Note;
        public IReadOnlyList<(string Source,string Target)> Copies { get; init; }=[];
        public IReadOnlyList<string> Folders { get; init; }=[];
    }

    public Result Run(long node,bool saved,ExportFormat format,string destination)
    {
        var (rows,_)=Rows(node,saved);
        if(format==ExportFormat.Copy)return Copy(rows,destination);
        var extension=format==ExportFormat.M3u?".m3u":".csv";
        if(!Path.GetExtension(destination).Equals(extension,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Välj en fil med ändelsen "+extension+".");
        string stage=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination))!,Path.GetRandomFileName());
        int written=0;
        var issues=new List<FileIssue>();
        using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            try{
                using(var writer=new StreamWriter(stream,new UTF8Encoding(format==ExportFormat.Csv),leaveOpen:true)){
                    string separator=CultureInfo.CurrentCulture.TextInfo.ListSeparator;
                    if(format==ExportFormat.Csv)
                        writer.WriteLine(string.Join(separator,rows.Columns.Cast<DataColumn>().Select(c=>Quote(c.ColumnName))));
                    else writer.WriteLine("#EXTM3U");
                    foreach(DataRow row in rows.Rows){
                        string source=(string)row["Sökväg"];
                        if(format==ExportFormat.Csv){
                            writer.WriteLine(string.Join(separator,row.ItemArray.Select( v=>Quote(Convert.ToString(v,CultureInfo.InvariantCulture)??""))));
                        }else{
                            if(Missing(row)||!File.Exists(source)){issues.Add(new(source,Missing(row)?"Död länk":"Filen finns inte"));continue;}
                            writer.WriteLine(source);
                        }
                        written++;
                    }
                }
                stream.Close();
                File.Move(stage,destination,true);
            }finally{stream.Close();File.Delete(stage);}
        }
        return new(written,rows.Rows.Count-written,issues);
    }

    /// <summary>The node's rows in export order: playlist order for a playlist, otherwise the library's default order.</summary>
    public (DataTable Rows,bool Playlist) Rows(long node,bool saved)
    {
        if(node<=0)throw new ArgumentOutOfRangeException(nameof(node));
        bool playlist=!saved && library.PlaylistIds().Contains(node);
        var query=Library.BuildQuery("",!playlist,[],viewId:saved?node:null,collection:saved?null:node,
            media:true,showMissing:!saved);
        return (library.Query(playlist ? Library.InPlaylistOrder(query,node) : query),playlist);
    }

    static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    public static bool Missing(DataRow row)=>Equals(row["Läsfel"],"Död länk");

    Result Copy(DataTable rows,string destination)
    {
        if(!Directory.Exists(destination))throw new DirectoryNotFoundException(destination);
        int copied=0;
        var issues=new List<FileIssue>();
        var copies=new List<(string,string)>();
        foreach(DataRow row in rows.Rows){
            string source=(string)row["Sökväg"];
            try{
                if(Missing(row))throw new IOException("Död länk");
                copies.Add((source,CopyFile(source,destination,Path.GetFileName(source))));
                copied++;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                issues.Add(new(source,ex.Message,Path.Combine(destination,Path.GetFileName(source))));
            }
        }
        return new(copied,rows.Rows.Count-copied,issues){Copies=copies};
    }

    /// <summary>Copies the rows with names from the template, in the same order and plan as the preview. Dead links and
    /// failures for single files are skipped with a reason; the first issue also reports a name that had to change on disk.</summary>
    public Result CopyNamed(DataTable rows,string? playlist,FileNameTemplate template,string destination)
    {
        if(!Directory.Exists(destination))throw new DirectoryNotFoundException(destination);
        var folders=new List<string>();
        var plans=TagFileTargets.PlanCopy(rows,playlist,template,destination);
        var results=TagToFile.Copy(plans,new ExportCopier(this,destination,folders));
        var issues=plans.Zip(results).Where(pair=>pair.Second.Error!=null).Select(pair=>new FileIssue(pair.Second.Source.Path,pair.Second.Error!,
            pair.First.RelativePath==null?null:Path.Combine(destination,pair.First.RelativePath))).ToList();
        string? note=plans.Zip(results).Where(pair=>pair.Second.Target is {} target &&
                !target.Equals(TagFileTargets.Resolve(destination,pair.First.RelativePath!),StringComparison.OrdinalIgnoreCase))
            .Select(pair=>$"{pair.First.Source.Path}{Environment.NewLine}Kopierades som {Path.GetRelativePath(destination,pair.Second.Target!)} eftersom namnet hade tagits.")
            .FirstOrDefault();
        int copied=results.Count(result=>result.Target!=null);
        return new(copied,results.Count-copied,issues,note){Folders=folders,
            Copies=results.Where(result=>result.Target!=null).Select(result=>(result.Source.Path,result.Target!)).ToList()};
    }

    /// <summary>Copies one file to a path relative to the base folder and returns the actual target. Missing subfolders are
    /// created and added to <paramref name="created"/>, outermost first; the target must stay under the base, also through
    /// existing links. An existing file or folder is never overwritten: the copy gets the suffix " (2)", " (3)" and so on,
    /// also if the folder changed after planning.</summary>
    public string CopyFile(string source,string baseFolder,string relativePath,List<string>? created=null)
    {
        if(!Directory.Exists(baseFolder))throw new DirectoryNotFoundException(baseFolder);
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseFolder)),target=TagFileTargets.Resolve(root,relativePath);
        string folder=Path.GetDirectoryName(target)!;
        if(target.Equals(Path.GetFullPath(source),StringComparison.OrdinalIgnoreCase))throw new IOException("Filen ligger redan i målmappen");
        if(TagFileTargets.Blocked(root,target) is {} blocked)throw new IOException(blocked);
        TagFileTargets.CreateFolder(folder,created);

        string name=Path.GetFileName(target);
        using var input=File.OpenRead(source);
        string stage=Path.Combine(folder,Path.GetRandomFileName());
        using var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        try{
            input.CopyTo(output);output.Close();
            for(int suffix=2;;suffix++){
                try{File.Move(stage,target);return target;}
                catch(IOException) when(File.Exists(target)||Directory.Exists(target)){
                    target=Path.Combine(folder,FileNames.Suffixed(name,suffix));
                }
            }
        }finally{output.Close();File.Delete(stage);}
    }
}
