using Microsoft.Data.Sqlite;
using MyLibrary.Search;
using System.Text.Json;

namespace MyLibrary.Data;

public partial class Library
{
    static readonly string[] SnapshotColumns = ["dir","name","stamp","size","artist","title","album","albumartist","comment","year","genre","track","composer","bpm","common","musical_key","energy","created","duration","disc","track_count","disc_count"];
    public static IEnumerable<string> RepairFields => Engine.Fields.Keys.Where(label=>label!="Alla vanliga");
    const string Subtree = """
        WITH RECURSIVE nodes(id) AS (SELECT $p0 UNION ALL SELECT n.id FROM collection_nodes n JOIN nodes ON n.parent=nodes.id)
        SELECT id FROM nodes
        """;

    static void InstallLinkRecovery(SqliteConnection c)
    {
        var snapshot=string.Join(",",SnapshotColumns.Select(col=>$"'{col}',old.{col}"));
        Exec(c,$"""
            CREATE TABLE IF NOT EXISTS missing_tracks(path TEXT PRIMARY KEY COLLATE NOCASE, metadata TEXT NOT NULL);
            DROP TRIGGER IF EXISTS collection_delete;
            DROP TRIGGER IF EXISTS collection_rename;
            DROP TRIGGER IF EXISTS remember_missing_track;
            CREATE TRIGGER remember_missing_track AFTER DELETE ON songs
            WHEN EXISTS(SELECT 1 FROM collection_links WHERE path=old.path) BEGIN
              INSERT OR REPLACE INTO missing_tracks VALUES(old.path,json_object({snapshot}));
            END;
            CREATE TRIGGER IF NOT EXISTS restore_found_track AFTER INSERT ON songs BEGIN
              DELETE FROM missing_tracks WHERE path=new.path;
            END;
            CREATE TRIGGER IF NOT EXISTS move_collection_links AFTER UPDATE OF path ON songs BEGIN
              UPDATE OR IGNORE collection_links SET path=new.path WHERE path=old.path;
              DELETE FROM collection_links WHERE path=old.path AND old.path<>new.path COLLATE NOCASE;
              DELETE FROM missing_tracks WHERE path=new.path;
            END;
            CREATE TRIGGER IF NOT EXISTS forget_unlinked_track AFTER DELETE ON collection_links
            WHEN NOT EXISTS(SELECT 1 FROM collection_links WHERE path=old.path) BEGIN
              DELETE FROM missing_tracks WHERE path=old.path;
            END;
            """);
    }

    static string IncludeMissing(string sql)
    {
        string columns=string.Join(",",SnapshotColumns);
        string snapshot=string.Join(",",SnapshotColumns.Select(col=>$"json_extract(metadata,'$.{col}')"));
        return $"WITH songs(path,error,{columns}) AS (SELECT path,error,{columns} FROM main.songs UNION ALL SELECT path,'Död länk',{snapshot} FROM missing_tracks) "+
            sql.Replace("SELECT name AS Filnamn","SELECT CASE WHEN error='Död länk' THEN '[Död länk] '||name ELSE name END AS Filnamn");
    }

    public sealed record MissingLink(long Node,string Folder,string Path,string Metadata)
    {
        public override string ToString(){
            using var data=JsonDocument.Parse(Metadata);
            return $"{Folder}  —  {data.RootElement.GetProperty("artist")} · {data.RootElement.GetProperty("title")}  —  {Path}";
        }
    }

    public List<MissingLink> MissingLinks(long node)
    {
        using var c=Open(true);
        using var cmd=Command(c,$"""
            SELECT n.id,n.name,m.path,m.metadata FROM collection_links l JOIN missing_tracks m ON l.path=m.path
            JOIN collection_nodes n ON n.id=l.node WHERE n.id IN ({Subtree}) ORDER BY n.name,m.path
            """,node);
        using var reader=cmd.ExecuteReader();
        List<MissingLink> links=[];
        while(reader.Read())links.Add(new(reader.GetInt64(0),reader.GetString(1),reader.GetString(2),reader.GetString(3)));
        return links;
    }

    public List<string> RepairCandidates(MissingLink link,string root,string[] fields)
    {
        using var c=Open(true);
        return RepairCandidates(c,link,root,fields);
    }

    static List<string> RepairCandidates(SqliteConnection c,MissingLink link,string root,string[] fields)
    {
        if(fields.Length==0 || fields.Except(RepairFields).Any())throw new ArgumentException("Välj giltiga matchningsfält.");
        using var data=JsonDocument.Parse(link.Metadata);
        using var cmd=Command(c,"",root);
        List<string> conditions=["EXISTS(SELECT 1 FROM roots WHERE path=$p0)", "under_root(dir,$p0)"];
        foreach(var field in fields.Distinct()){
            var column=Engine.Fields[field];
            string value=data.RootElement.GetProperty(column).ToString();
            string normalized=Engine.Words(value);
            if(normalized.Length==0)return [];
            string param="$v"+cmd.Parameters.Count;
            conditions.Add($"words(coalesce({column},''))={param}");
            cmd.Parameters.AddWithValue(param,normalized);
        }
        cmd.CommandText="SELECT path FROM songs WHERE "+string.Join(" AND ",conditions)+" ORDER BY path";
        using var reader=cmd.ExecuteReader();
        List<string> paths=[];
        while(reader.Read())paths.Add(reader.GetString(0));
        return paths;
    }

    public void RepairLink(MissingLink link,string root,string[] fields,string[] selected)
    {
        if(selected.Length==0)throw new ArgumentException("Markera minst en ersättningsfil.");
        using var c=Open();using var tx=c.BeginTransaction();
        using var check=Command(c,"SELECT metadata FROM missing_tracks JOIN collection_links USING(path) WHERE node=$p0 AND path=$p1",link.Node,link.Path);
        if(check.ExecuteScalar() as string!=link.Metadata)throw new IOException("Länken har ändrats. Öppna förhandsgranskningen igen.");
        var valid=RepairCandidates(c,link,root,fields).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var path in selected.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(!valid.Contains(path) || !File.Exists(path))throw new IOException("Ersättningsfilen saknas eller har ändrats: "+path);
            Exec(c,"INSERT OR IGNORE INTO collection_links(node,path) VALUES($p0,$p1)",link.Node,path);
        }
        Exec(c,"DELETE FROM collection_links WHERE node=$p0 AND path=$p1",link.Node,link.Path);
        tx.Commit();
    }
}

