using Microsoft.Data.Sqlite;
using MyLibrary.Scanning;
using MyLibrary.Search;

namespace MyLibrary.Data;

public partial class Library
{
    internal static bool ContainsFolder(SqliteConnection c,string dir)
    {
        using var cmd = Command(c,"SELECT path FROM roots");
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var root=reader.GetString(0);
            if (UnderRoot(dir,root)) return true;
        }
        return false;
    }

    string MoveToFolder(string path,string folder)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new IOException("Ange den fullständiga sökvägen till en befintlig mapp.");
        folder=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Mappen finns inte: "+folder);
        string destination=Path.Combine(folder,Path.GetFileName(path));
        return destination.Equals(path,StringComparison.OrdinalIgnoreCase) ? path : MoveTo(path,destination);
    }

    /// <summary>Renames or moves a file to a full destination path without overwriting. A rename in the same folder keeps
    /// <see cref="Rename"/>'s handling of case-only names; songs.path triggers carry playlist and history references along.</summary>
    public string MoveFile(string source,string destination)
    {
        destination=Path.GetFullPath(destination);
        if (destination == source) return source;
        string folder=Path.GetDirectoryName(destination)!;
        if (folder.Equals(Path.GetDirectoryName(source),StringComparison.OrdinalIgnoreCase)) return Rename(source,Path.GetFileName(destination),false);
        if (!Path.GetExtension(destination).Equals(Path.GetExtension(source),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Behåll filens ursprungliga filändelse.");
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Mappen finns inte: "+folder);
        return MoveTo(source,destination);
    }

    string MoveTo(string path,string destination)
    {
        string folder=Path.GetDirectoryName(destination)!, name=Path.GetFileName(destination);
        using var c=Open();
        using var tx=c.BeginTransaction();
        File.Move(path,destination);
        if (File.Exists(path))
        {
            // Windows can leave the source behind after a cross-volume copy.
            File.Delete(destination);
            throw new IOException("Källfilen kunde inte tas bort.");
        }
        try
        {
            if (ContainsFolder(c,folder))
            {
                if (Scanner.IsWave(path)) Exec(c,"UPDATE songs SET title=$p0 WHERE path=$p1",Path.GetFileNameWithoutExtension(name),path);
                using var update=Command(c,"UPDATE songs SET path=$p0,dir=$p1,stamp=$p2,size=$p3,name=$p5,common=norm($p5||' '||artist||' '||title||' '||album) WHERE path=$p4",
                    destination,folder,File.GetLastWriteTimeUtc(destination).Ticks,new FileInfo(destination).Length,path,name);
                if(update.ExecuteNonQuery()==0) Scanner.IndexFile(c,new FileInfo(destination));
            }
            else Exec(c,"DELETE FROM songs WHERE path=$p0",path);
            tx.Commit();
        }
        catch
        {
            File.Move(destination,path);
            throw;
        }
        return destination;
    }
}
