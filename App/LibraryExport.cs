using System.Data;
using System.Globalization;
using System.Text;
using MyLibrary.Data;

namespace MyLibrary.App;

public enum ExportFormat { M3u, Csv, Copy }

public static class LibraryExport
{
    public sealed record Result(int Exported,int Skipped,string? FirstIssue);

    public static Result Run(Library library,long node,bool saved,ExportFormat format,string destination)
    {
        if(node<=0)throw new ArgumentOutOfRangeException(nameof(node));
        var query=Library.BuildQuery("",true,[],viewId:saved?node:null,collection:saved?null:node,
            media:true,showMissing:!saved);
        var rows=library.Query(query);
        if(format==ExportFormat.Copy)return Copy(rows,destination);
        var extension=format==ExportFormat.M3u?".m3u":".csv";
        if(!Path.GetExtension(destination).Equals(extension,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Välj en fil med ändelsen "+extension+".");
        string stage=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination))!,Path.GetRandomFileName());
        int written=0;
        string? firstIssue=null;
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
                            if(Missing(row)||!File.Exists(source)){firstIssue??=source;continue;}
                            writer.WriteLine(source);
                        }
                        written++;
                    }
                }
                stream.Close();
                File.Move(stage,destination,true);
            }finally{stream.Close();File.Delete(stage);}
        }
        return new(written,rows.Rows.Count-written,firstIssue);
    }

    static string Quote(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
    static bool Missing(DataRow row)=>Equals(row["Läsfel"],"Död länk");

    static Result Copy(DataTable rows,string destination)
    {
        if(!Directory.Exists(destination))throw new DirectoryNotFoundException(destination);
        int copied=0;
        string? firstIssue=null;
        foreach(DataRow row in rows.Rows){
            string source=(string)row["Sökväg"];
            try{
                if(Missing(row))throw new IOException("Död länk");
                string name=Path.GetFileName(source);
                string target=Path.Combine(destination,name);
                if(Path.GetFullPath(target).Equals(Path.GetFullPath(source),StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Filen ligger redan i målmappen");
                using var input=File.OpenRead(source);
                string stage=Path.Combine(destination,Path.GetRandomFileName());
                using var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                try{
                    input.CopyTo(output);output.Close();
                    for(int suffix=2;;suffix++){
                        try{File.Move(stage,target);break;}
                        catch(IOException) when(File.Exists(target)||Directory.Exists(target)){
                            target=Path.Combine(destination,$"{Path.GetFileNameWithoutExtension(name)} ({suffix}){Path.GetExtension(name)}");
                        }
                    }
                    copied++;
                }finally{output.Close();File.Delete(stage);}
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                firstIssue??=source+Environment.NewLine+ex.Message;
            }
        }
        return new(copied,rows.Rows.Count-copied,firstIssue);
    }
}
