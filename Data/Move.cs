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
        string name=Path.GetFileName(path), destination=Path.Combine(folder,name);
        if (destination.Equals(path,StringComparison.OrdinalIgnoreCase)) return path;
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
                using var update=Command(c,"UPDATE songs SET path=$p0,dir=$p1,stamp=$p2,size=$p3 WHERE path=$p4",destination,folder,
                    File.GetLastWriteTimeUtc(destination).Ticks,new FileInfo(destination).Length,path);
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
