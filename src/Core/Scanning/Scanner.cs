using MyLibrary.Data;
using MyLibrary.Search;
using Microsoft.Data.Sqlite;

namespace MyLibrary.Scanning;

public sealed record ScanCheckpoint(string[] Pending,string[] Visited, string? Folder=null, bool Recursive=true);

public record ScanResult(int Changed, int Errors, string? LastError);
public class Scanner(Library db) : IScanner
{
    public static bool Supported(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".aif" or ".wav";
    internal static bool IsWave(string path)=>Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase);
    public ScanResult Run(string selected, CancellationToken token, Action<string>? progress = null, Action<List<string>,bool>? committed = null,
        ScanCheckpoint? resume=null, Action<ScanCheckpoint>? interrupted=null, string? folder=null, bool recursive=true)
    {
        var roots = db.Paths("roots");
        folder=resume?.Folder ?? folder;
        recursive=resume?.Recursive ?? recursive;
        var todo = new Stack<string>((resume?.Pending ?? (folder==null ? roots.ToArray() : [folder])).Reverse());
        if (folder==null && resume==null && selected != "" && roots.Any(r => Same(r, selected) || selected.StartsWith(Library.Prefix(r), StringComparison.OrdinalIgnoreCase))) todo.Push(selected);
        var visited = new HashSet<string>(resume?.Visited ?? [],StringComparer.OrdinalIgnoreCase);
        int changed = 0, errors = 0; string? last = null;
        using var c = db.Open();
        long DataVersion(){
            using var cmd=Library.Command(c,"PRAGMA data_version");
            return (long)cmd.ExecuteScalar()!;
        }
        while (todo.TryPop(out var dir))
        {
            if (!visited.Add(dir)) continue;
            try
            {
                token.ThrowIfCancellationRequested();
                progress?.Invoke(dir);
                long snapshot=DataVersion();
                var info = new DirectoryInfo(dir);
                var children = info.GetDirectories().Where(d => d.LinkTarget is null).Select(d => d.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var files = info.GetFiles().Where(f => Supported(f.Name)).ToArray();
                if (!Library.ContainsFolder(c,dir)) continue;

                var cached = new Dictionary<string, (long Stamp, long Size, bool Error)>(StringComparer.OrdinalIgnoreCase);
                using (var cmd = Library.Command(c, "SELECT path,stamp,size,(error<>'' OR musical_key IS NULL OR energy IS NULL OR created IS NULL OR duration IS NULL OR disc IS NULL OR track_count IS NULL OR disc_count IS NULL) FROM songs WHERE dir=$p0", dir))
                using (var reader = cmd.ExecuteReader()) while (reader.Read()) cached[reader.GetString(0)] = (reader.GetInt64(1), reader.GetInt64(2), reader.GetBoolean(3));
                bool hadSongs=cached.Count>0;
                var paths = new List<string>();
                var pending=new List<(string Path,object[] Values,string Error)>();
                bool foldersChanged=hadSongs!=(files.Length>0);
                foreach (var f in files)
                {
                    token.ThrowIfCancellationRequested();
                    if (cached.Remove(f.FullName, out var old) && !old.Error && old.Stamp == f.LastWriteTimeUtc.Ticks && old.Size == f.Length) continue;
                    var values=ReadFile(f,out var error);
                    pending.Add((f.FullName,values,error));
                }
                token.ThrowIfCancellationRequested();
                using var tx=c.BeginTransaction();
                // A concurrent edit, removal or rename invalidates this directory snapshot.
                if(DataVersion() != snapshot){
                    visited.Remove(dir);
                    todo.Push(dir);
                    continue;
                }
                using var insertFolder = Library.Command(c,"INSERT OR IGNORE INTO folders VALUES($p0,$p1)",dir,info.Parent?.FullName ?? "");
                insertFolder.ExecuteNonQuery();
                using var upsert=CreateUpsert(c);
                foreach(var entry in pending){
                    token.ThrowIfCancellationRequested();
                    WriteFile(upsert,entry.Values);
                    paths.Add(entry.Path);
                    if(entry.Error.Length>0){errors++;last=Path.GetFileName(entry.Path)+" — "+entry.Error;}
                    changed++;
                }
                foldersChanged |= cached.Count>0; // A saved view can lose its last member in this directory.
                foreach (var path in cached.Keys) { Library.Exec(c, "DELETE FROM songs WHERE path=$p0", path); paths.Add(path); changed++; }
                var removed = new List<string>();
                using (var cmd = Library.Command(c, "SELECT path FROM folders WHERE parent=$p0", dir))
                using (var reader = cmd.ExecuteReader()) while (reader.Read()) if (!children.Contains(reader.GetString(0))) removed.Add(reader.GetString(0));
                foreach (var path in removed)
                {
                    var prefix = Library.Prefix(path);
                    using (var delete = Library.Command(c, "DELETE FROM songs WHERE dir=$p0 OR substr(dir,1,length($p1))=$p1 COLLATE NOCASE RETURNING path", path, prefix))
                    using (var deleted = delete.ExecuteReader())
                        while(deleted.Read()) paths.Add(deleted.GetString(0));
                    foldersChanged = true;
                    Library.Exec(c, "DELETE FROM folders WHERE path=$p0 OR substr(path,1,length($p1))=$p1 COLLATE NOCASE", path, prefix); changed++;
                }
                token.ThrowIfCancellationRequested();
                tx.Commit();
                if(recursive) foreach (var child in children) todo.Push(child);
                if (foldersChanged || paths.Count>0) committed?.Invoke(paths,foldersChanged);
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested)
            {
                visited.Remove(dir);
                todo.Push(dir);
                interrupted?.Invoke(new(todo.ToArray(),visited.ToArray(),folder,recursive));
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors++; last = dir + " — " + ex.Message; }
        }
        return new(changed, errors, last);
    }
    internal static string IndexFile(SqliteConnection c, FileInfo f)
    {
        using var upsert=CreateUpsert(c);
        WriteFile(upsert,ReadFile(f,out var error));
        return error;
    }

    static object[] ReadFile(FileInfo f,out string error)
    {
        string[] tags = new string[TagFields.Length]; error = ""; long seconds=-1;
        long tracks=0,discs=0;
        try
        {
            TagLib.File ReadAudio(){
                try{return TagLib.File.Create(f.FullName,TagLib.ReadStyle.Average);}
                catch(TagLib.CorruptFileException){return TagLib.File.Create(f.FullName,TagLib.ReadStyle.None);}
            }
            using var audio=ReadAudio();
            if(audio.Properties?.Duration is {} duration && duration>TimeSpan.Zero)seconds=(long)duration.TotalSeconds;
            if(!IsWave(f.Name)){
                var t = audio.GetTag(TagLib.TagTypes.Id3v2, false) ?? audio.GetTag(TagLib.TagTypes.Id3v1, false);
                tracks=t?.TrackCount??0;discs=t?.DiscCount??0;
                tags = Array.ConvertAll(TagFields, field => Library.ReadCell(t,field));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { error = ex.Message;  }
        if(IsWave(f.Name))tags[1]=Path.GetFileNameWithoutExtension(f.Name);
        var values = new List<object> { f.FullName, f.DirectoryName!, f.Name, f.LastWriteTimeUtc.Ticks, f.Length };
        values.AddRange(tags.Select(s => s ?? "")); values.Add(Engine.Normalize(string.Join(" ", new[] { f.Name }.Concat(tags.Take(3))))); values.Add(error); values.Add(f.CreationTimeUtc.Ticks); values.Add(seconds);
        values.Add(tracks);values.Add(discs);
        return values.ToArray();
    }

    static SqliteCommand CreateUpsert(SqliteConnection c)
    {
        string[] columns=["path","dir","name","stamp","size","artist","title","album","albumartist","comment","year","genre","track","composer","bpm","musical_key","energy","disc","common","error","created","duration","track_count","disc_count"];
        var placeholders=string.Join(",",Enumerable.Range(0,columns.Length).Select(i=>"$p"+i));
        var updates=string.Join(",",columns.Skip(1).Select(col=>col+"=excluded."+col));
        var cmd=c.CreateCommand();
        cmd.CommandText=$"INSERT INTO songs({string.Join(",",columns)}) VALUES({placeholders}) ON CONFLICT(path) DO UPDATE SET {updates}";
        for(int i=0;i<columns.Length;i++)cmd.Parameters.Add(new SqliteParameter("$p"+i,DBNull.Value));
        return cmd;
    }

    static void WriteFile(SqliteCommand cmd,object[] values)
    {
        for(int i=0;i<values.Length;i++)cmd.Parameters[i].Value=values[i];
        cmd.ExecuteNonQuery();
    }
    private static bool Same(string a, string b) => StringComparer.OrdinalIgnoreCase.Equals(a, b);
    private static readonly string[] TagFields = ["Artist","Titel","Album","Albumartist","Kommentar","År","Genre","Spårnummer","Kompositör","BPM","Key","Energi","Disknummer"];
}


