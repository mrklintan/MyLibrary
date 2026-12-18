using System.Data;
using MyLibrary.Data;
using MyLibrary.TagFileNames;

namespace MyLibrary.App;

/// <summary>Connects the TagFileNames module to library rows, export copying and library renames.</summary>
public static class TagFileTargets
{
    /// <summary>The full target under the base folder, or an error if the relative path would leave it.</summary>
    public static string Resolve(string baseFolder,string relativePath)
    {
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseFolder)),target=Path.GetFullPath(Path.Combine(root,relativePath));
        if(Path.IsPathRooted(relativePath)||!target.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Målet hamnar utanför den valda målmappen.");
        return target;
    }

    /// <summary>True when another file or folder holds the target. The source itself does not count.</summary>
    public static bool Occupied(string baseFolder,string source,string relativePath)
    {
        if(!Path.IsPathFullyQualified(baseFolder)||!Directory.Exists(baseFolder))return false;
        string target=Resolve(baseFolder,relativePath);
        return (File.Exists(target)||Directory.Exists(target)) && !target.Equals(Path.GetFullPath(source),StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Why the target's folder under the base cannot be used: a file holds a subfolder name or an existing
    /// subfolder is a link. Null when every level is a folder or does not exist yet.</summary>
    public static string? Blocked(string baseFolder,string target)
    {
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseFolder)),folder=Path.GetDirectoryName(target)!;
        for(string level=root;level.Length<folder.Length;){
            level=Path.Combine(level,folder[(level.Length+1)..].Split(Path.DirectorySeparatorChar)[0]);
            if(File.Exists(level))return $"Filen {Path.GetFileName(level)} blockerar undermappen.";
            if(!Directory.Exists(level))return null;
            if(new DirectoryInfo(level).Attributes.HasFlag(FileAttributes.ReparsePoint))
                return $"Undermappen {Path.GetFileName(level)} är en länk och används inte som mål.";
        }
        return null;
    }

    /// <summary>The row's tags keyed by the module's field ids. Nr, Filnamn and Spellista are added by the planner.</summary>
    public static TagFileSource Source(DataRow row,int number)=>new((string)row["Sökväg"],number,
        TagFields.All.Where(field=>row.Table.Columns.Contains(field.Name) && field.Id is not (TagFields.FileName or TagFields.Number or TagFields.Playlist))
            .ToDictionary(field=>field.Id,field=>row[field.Name] is DBNull?null:Convert.ToString(row[field.Name])),
        row.Table.ExtendedProperties["TrackWidths"] is Dictionary<string,int> widths?widths.GetValueOrDefault((string)row["Sökväg"],2):2);

    /// <summary>Plans the export rows in order. Nr is the row's place among all rows; a dead link keeps its number and is skipped.</summary>
    public static IReadOnlyList<TagFilePlan> PlanCopy(DataTable rows,string? playlist,FileNameTemplate template,string baseFolder)=>
        Plan(rows.Rows.Cast<DataRow>().ToList(),playlist,template,_=>baseFolder,false);

    /// <summary>Plans new names for the rows in their visible order, each relative to its own folder. A name that is
    /// already right is noted as unchanged.</summary>
    public static IReadOnlyList<TagFilePlan> PlanRename(IReadOnlyList<DataRow> rows,string? playlist,FileNameTemplate template)=>
        Plan(rows,playlist,template,source=>Path.GetDirectoryName(source)!,true).Select(plan=>
            plan.RelativePath!=null && plan.Error==null && Resolve(Path.GetDirectoryName(plan.Source.Path)!,plan.RelativePath)==plan.Source.Path
                ? plan with{Notes=[Unchanged,..plan.Notes]} : plan).ToList();

    public const string Unchanged="Oförändrad.";

    static IReadOnlyList<TagFilePlan> Plan(IReadOnlyList<DataRow> rows,string? playlist,FileNameTemplate template,Func<string,string> folder,bool ownFolder)
    {
        var sources=rows.Select((row,index)=>(Row:row,Source:Source(row,index+1))).ToList();
        var live=TagToFile.Plan(template,sources.Where(item=>!LibraryExport.Missing(item.Row)).Select(item=>item.Source).ToList(),
            rows.Count,playlist,(source,relative)=>Occupied(folder(source),source,relative),ownFolder).ToDictionary(plan=>plan.Source.Number);
        return sources.Select(item=>live.GetValueOrDefault(item.Source.Number) is {} plan
            ? plan.RelativePath!=null && folder(plan.Source.Path) is var root && Directory.Exists(root) && Blocked(root,Resolve(root,plan.RelativePath)) is {} why ? plan with{Error=why} : plan
            : new TagFilePlan(item.Source,null,[],"Död länk")).ToList();
    }

    /// <summary>Reads tags from the rows' file names. WAV files, files with a read error, dead links and read-only files are skipped.</summary>
    public static IReadOnlyList<FileTagPlan> PlanImport(IReadOnlyList<DataRow> rows,FileNameTemplate template)=>
        FileToTag.Plan(template,rows.Select((row,index)=>Source(row,index+1)).ToList(),ImportValue)
            .Select((plan,index)=>{
                string? error=Skipped(rows[index])??plan.Error??plan.Fields.FirstOrDefault(field=>field.Invalid)?.Note;
                return error==null?plan:plan with{Error=error};
            }).ToList();

    static string? Skipped(DataRow row)
    {
        string path=(string)row["Sökväg"];
        if(LibraryExport.Missing(row))return "Död länk";
        if(Scanning.Scanner.IsWave(path))return "WAV-filer har inga taggar att skriva.";
        if(row["Läsfel"] is string {Length:>0})return "Filen har ett läsfel och saknas i indexet.";
        if(!File.Exists(path))return "Filen finns inte.";
        return File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)?"Filen är skrivskyddad.":null;
    }

    // A number read from a name must be positive; an empty cell is the way to clear it.
    static string ImportValue(string field,string value)
    {
        value=Library.NormalizeTag(field,value);
        return value=="0" && field is "År" or "Spårnummer" or "Disknummer" or "BPM" ? throw new ArgumentException("Ange ett positivt heltal.") : value;
    }

    /// <summary>Writes each plan's changed fields together through <see cref="ILibrary.SetIndexedTags"/>, one file replacement per
    /// file. A file where any field's indexed value has changed since the preview is not written. Errors are reported per file
    /// and the run continues.</summary>
    public static IReadOnlyList<FileTagResult> Import(ILibrary library,IReadOnlyList<FileTagPlan> plans,Action<Library.TagEdit> written,IProgress<int>? progress=null)=>
        FileToTag.Write(plans,(path,fields)=>{
            try{
                foreach(var edit in library.SetIndexedTags(path,fields.Select(field=>(TagFields.Name(field.Id)!,field.Value!,(string?)field.Old)).ToList()))written(edit);
                return null;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException
                or TagLib.CorruptFileException or TagLib.UnsupportedFormatException or Microsoft.Data.Sqlite.SqliteException){return ex.Message;}
        },progress);

    /// <summary>Creates the folder and adds each folder it had to create to <paramref name="created"/>, outermost first.</summary>
    public static void CreateFolder(string folder,List<string>? created)
    {
        var missing=new List<string>();
        for(string? dir=folder;dir!=null && !Directory.Exists(dir);dir=Path.GetDirectoryName(dir))missing.Insert(0,dir);
        Directory.CreateDirectory(folder);
        created?.AddRange(missing);
    }
}

/// <summary>Copy mode for export: a new copy under the base folder through <see cref="LibraryExport.CopyFile"/>.</summary>
public sealed class ExportCopier(LibraryExport exporter,string baseFolder,List<string>? created=null) : ITagFileCopier
{
    public bool Occupied(string source,string relativePath)=>TagFileTargets.Occupied(baseFolder,source,relativePath);
    internal List<CopiedFile> Copies { get; }=[];
    public string Copy(string source,string relativePath)
    {
        var copy=exporter.CopyVerified(source,baseFolder,relativePath,created);
        Copies.Add(copy);
        return copy.Target;
    }
}

/// <summary>Rename mode: moves the existing file through <see cref="ILibrary.MoveFile"/>, which keeps index, playlists and
/// history in step. Targets are relative to <paramref name="baseFolder"/>, or to each file's own folder when it is null.
/// Folders it creates are added to <paramref name="created"/>, outermost first. Outside the library's roots the song leaves
/// the index, as with any move there.</summary>
public sealed class LibraryRenamer(ILibrary library,string? baseFolder=null,List<string>? created=null) : ITagFileRenamer
{
    string Base(string source)=>baseFolder??Path.GetDirectoryName(source)!;
    public bool Occupied(string source,string relativePath)=>TagFileTargets.Occupied(Base(source),source,relativePath);
    public string Rename(string source,string relativePath)
    {
        string root=Base(source),target=TagFileTargets.Resolve(root,relativePath);
        if(target==source)return source;
        if(TagFileTargets.Blocked(root,target) is {} blocked)throw new IOException(blocked);
        TagFileTargets.CreateFolder(Path.GetDirectoryName(target)!,created);
        // MoveFile moves the file back when the index fails, so the error belongs to this file only.
        try{return library.MoveFile(source,target);}
        catch(Exception ex) when(ex is ArgumentException or Microsoft.Data.Sqlite.SqliteException){throw new IOException(ex.Message,ex);}
    }
}
