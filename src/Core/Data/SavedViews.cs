using Microsoft.Data.Sqlite;
using MyLibrary.Search;

namespace MyLibrary.Data;

public partial class Library
{
    public static readonly Dictionary<string,string> FileCriteria=new()
    {
        ["Filnamn"]="name", ["Filstorlek"]="size", ["Skapandedatum"]="created", ["Ändringsdatum"]="stamp",
        ["Längd"]="duration", ["Mappsökväg"]="dir", ["Läsfel"]="error"
    };
    public static bool CanFindDuplicates(IEnumerable<string> fields)
    {
        var selected=fields.Distinct().ToArray();
        return selected.All(f=>FileCriteria.ContainsKey(f) || (f!="Alla vanliga" && Engine.Fields.ContainsKey(f)))
            && (selected.Any(FileCriteria.ContainsKey) || selected.Length>=2);
    }

    const string RootOwnerCondition = """
        (SELECT r.path FROM roots r WHERE under_root(songs.dir,r.path)
         ORDER BY length(r.path) DESC LIMIT 1)=$root COLLATE NOCASE
        """;

    public long SaveDuplicates(IEnumerable<string> fields,string? root=null,SearchQuery? source=null)
    {
        var selected=fields.Distinct().ToArray();
        if(!CanFindDuplicates(selected)) throw new ArgumentException("Välj minst två ID3-fält eller minst ett filfält.");
        var columns=selected.Select(f=>FileCriteria.TryGetValue(f,out var c)?c:Engine.Fields[f]).ToArray();
        string Match(string col)=>col switch {
            "stamp" or "created" => $"local_day({col})",
            "size" or "duration" => col,
            "dir" or "error" => $"{col} COLLATE NOCASE",
            "name" or "musical_key" => $"lower(trim({col}))",
            _ => $"norm({col})"
        };
        var keys=string.Join(", ",columns.Select(Match));
        var present=string.Join(" AND ",columns.Select(c=>c=="duration"?"duration>=0":$"{c} IS NOT NULL AND length(trim({c}))>0"));
        var parameters=source?.Parameters.ToDictionary()??new Dictionary<string,string>();
        if(source!=null)present+=" AND path IN (SELECT Sökväg FROM ("+source.Sql+"))";
        if(root!=null){
            present+=" AND (dir=$root OR substr(dir,1,length($prefix))=$prefix COLLATE NOCASE) AND "+RootOwnerCondition;
            parameters["$root"]=root;
            parameters["$prefix"]=Prefix(root);
        }
        return SaveView("Dublett sök",$"""
            SELECT path, dense_rank() OVER (ORDER BY {keys}) FROM
            (SELECT *, count(*) OVER (PARTITION BY {keys}) AS copies FROM songs WHERE {present})
            WHERE copies>1
            """,parameters);
    }

    public sealed record DuplicateFile(string Path,string Artist,string Title,string Album,long Size,long Stamp)
    {
        public string? Memberships { get; init; }
    }

    public List<DuplicateFile> DuplicateGroup(long view,long group)
    {
        using var c=Open(true);
        return DuplicateGroup(c,view,group,visible:true);
    }

    static List<DuplicateFile> DuplicateGroup(SqliteConnection c,long view,long group,bool visible=false)
    {
        using var cmd=Command(c,$"""
            SELECT s.path,s.artist,s.title,s.album,s.size,s.stamp FROM songs s
            JOIN {(visible?"visible_members":"saved_members")} m ON s.path=m.path JOIN saved_views v ON v.id=m.view_id
            WHERE v.kind='Dublett sök' AND v.id=$p0 AND m.group_no=$p1 ORDER BY s.path
            """,view,group);
        using var r=cmd.ExecuteReader();
        var files=new List<DuplicateFile>();
        while(r.Read())files.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt64(4),r.GetInt64(5)));
        return files;
    }

    public string RecycleDuplicate(long view,long group,DuplicateFile file,Action<string> recycle)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        var members=DuplicateGroup(c,view,group);
        bool Current(DuplicateFile f){
            var info=new FileInfo(f.Path);
            return info.Exists && info.Length==f.Size && info.LastWriteTimeUtc.Ticks==f.Stamp;
        }
        if(!members.Contains(file) || !Current(file))
            throw new IOException("Filen har ändrats. Skanna biblioteket och granska gruppen igen.");
        var memberships=Recycle(c,file.Path,recycle);
        tx.Commit();
        return memberships;
    }

    /// <summary>Moves a file from the main list to the Recycle Bin and removes it from the index, if it still has the given version.</summary>
    public string RecycleFile(string path,FileVersion version,Action<string> recycle)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        if(!File.Exists(path) || FileVersion.Read(path)!=version)throw new IOException("Filen har ändrats sedan den lästes. Läs om listan.");
        var memberships=Recycle(c,path,recycle);
        tx.Commit();
        return memberships;
    }

    // The index row goes first so a failed recycle rolls back with the caller's transaction.
    static string Recycle(SqliteConnection c,string path,Action<string> recycle)
    {
        Exec(c,"UPDATE saved_views SET restore_key=hex(randomblob(16)) WHERE restore_key IS NULL AND id IN (SELECT view_id FROM saved_members WHERE path=$p0)",path);
        using var snapshot=Command(c,"""
            SELECT json_group_array(json_array(v.restore_key,m.group_no,m.marked))
            FROM saved_members m JOIN saved_views v ON v.id=m.view_id WHERE m.path=$p0
            """,path);
        var memberships=(string)snapshot.ExecuteScalar()!;
        Exec(c,"DELETE FROM songs WHERE path=$p0",path);
        recycle(path);
        if(File.Exists(path))throw new IOException("Filen ligger fortfarande kvar på sin plats.");
        return memberships;
    }

    public List<string> ReviewMarks(long view)
    {
        using var c=Open(true);
        using var cmd=Command(c,"SELECT path FROM visible_members WHERE view_id=$p0 AND marked=1",view);
        using var reader=cmd.ExecuteReader();
        var paths=new List<string>();
        while(reader.Read())paths.Add(reader.GetString(0));
        return paths;
    }

    public void SaveReviewMarks(long view,IEnumerable<string> paths)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        Exec(c,"UPDATE saved_members SET marked=0 WHERE view_id=$p0 AND marked=1",view);
        Exec(c,"UPDATE saved_members SET marked=1 WHERE view_id=$p0 AND path IN (SELECT value FROM json_each($p1))",
            view,System.Text.Json.JsonSerializer.Serialize(paths));
        tx.Commit();
    }

    public long SaveSearch(SearchQuery query) =>
        SaveView("Sök","SELECT Sökväg,0 FROM ("+query.Sql+")",query.Parameters);

    long SaveView(string kind,string select,Dictionary<string,string> parameters)
    {
        using var c=Open();
        c.CreateFunction<long,long>("local_day",ticks=>new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().Date.Ticks,true);
        using var tx=c.BeginTransaction();
        string basis=$"{kind} {DateTime.Now:yyyy-MM-dd}";
        string name=basis;
        using var exists=Command(c,"SELECT count(*) FROM saved_views WHERE name=$p0",name);
        for(int i=2;(long)exists.ExecuteScalar()!>0;i++) {
            name=$"{basis} ({i})"; exists.Parameters[0].Value=name;
        }
        using var create=Command(c,"INSERT INTO saved_views(name,kind) VALUES($p0,$p1) RETURNING id",name,kind);
        long id=(long)create.ExecuteScalar()!;
        using var members=c.CreateCommand();
        members.CommandText="INSERT INTO saved_members(view_id,path,group_no) SELECT $newView,s.* FROM ("+select+") s";
        members.Parameters.AddWithValue("$newView",id);
        foreach(var pair in parameters)members.Parameters.AddWithValue(pair.Key,pair.Value);
        members.ExecuteNonQuery();
        tx.Commit();
        return id;
    }

    public void RemoveView(long id)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        Exec(c,"DELETE FROM saved_members WHERE view_id=$p0",id);
        Exec(c,"DELETE FROM saved_views WHERE id=$p0",id);
        tx.Commit();
    }

    public void RenameView(long id,string name)
    {
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Ange ett namn.");
        using var c=Open();
        Exec(c,"UPDATE saved_views SET name=$p0 WHERE id=$p1",name.Trim(),id);
    }

    public void MoveView(long id,long? parent)
    {
        using var c=Open();
        if(parent.HasValue)
            Exec(c,"INSERT INTO view_placement(view_id,parent) VALUES($p0,$p1) ON CONFLICT(view_id) DO UPDATE SET parent=excluded.parent",id,parent.Value);
        else
            Exec(c,"DELETE FROM view_placement WHERE view_id=$p0",id);
    }

    public List<(long Id,string Name,bool Duplicates,List<string> Dirs,long? Parent)> Views()
    {
        using var c=Open();
        using var cmd=Command(c,"""
            SELECT v.id,v.name,v.kind,s.dir,p.parent FROM saved_views v
            LEFT JOIN view_placement p ON p.view_id=v.id
            LEFT JOIN visible_members m ON v.id=m.view_id LEFT JOIN songs s ON s.path=m.path
            GROUP BY v.id,s.dir ORDER BY v.id,s.dir
            """);
        using var r=cmd.ExecuteReader();
        var result=new List<(long Id,string Name,bool Duplicates,List<string> Dirs,long? Parent)>();
        while(r.Read()){
            long id=r.GetInt64(0);
            if(result.Count==0 || result[^1].Id!=id) result.Add((id,r.GetString(1),r.GetString(2)=="Dublett sök",new(),r.IsDBNull(4)?null:r.GetInt64(4)));
            if(!r.IsDBNull(3)) result[^1].Dirs.Add(r.GetString(3));
        }
        return result;
    }

    public List<string> MusicDirectories()
    {
        using var c=Open(); using var cmd=Command(c,"SELECT DISTINCT dir FROM songs ORDER BY dir");
        using var r=cmd.ExecuteReader(); var dirs=new List<string>();
        while(r.Read())dirs.Add(r.GetString(0));
        return dirs;
    }
}
