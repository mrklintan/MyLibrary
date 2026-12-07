using Microsoft.Data.Sqlite;

namespace MyLibrary.Data;

public partial class Library
{
    internal const string CollectionSchema = """
        CREATE TABLE IF NOT EXISTS collection_nodes(
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            parent INTEGER REFERENCES collection_nodes(id) ON DELETE CASCADE,
            name TEXT NOT NULL COLLATE NOCASE);
        CREATE UNIQUE INDEX IF NOT EXISTS collection_names ON collection_nodes(ifnull(parent,0),name);
        CREATE INDEX IF NOT EXISTS collection_parent ON collection_nodes(parent);
        CREATE TABLE IF NOT EXISTS collection_links(
            node INTEGER NOT NULL REFERENCES collection_nodes(id) ON DELETE CASCADE,
            path TEXT NOT NULL COLLATE NOCASE, PRIMARY KEY(node,path));
        CREATE INDEX IF NOT EXISTS collection_paths ON collection_links(path);
        """;
    public sealed record CollectionNode(long Id,long? ParentId,string Name,long Links,long Children);
    public List<CollectionNode> Collections()
    {
        using var c=Open(true);
        using var schema=Command(c,"SELECT 1 FROM sqlite_master WHERE type='table' AND name='collection_nodes'");
        if(schema.ExecuteScalar()==null)return [];
        using var cmd=Command(c,"""
            SELECT id,parent,name,(SELECT count(*) FROM collection_links WHERE node=n.id),
              (SELECT count(*) FROM collection_nodes WHERE parent=n.id)
            FROM collection_nodes n ORDER BY name,id
            """);
        using var r=cmd.ExecuteReader();
        List<CollectionNode> nodes=[];
        while(r.Read())nodes.Add(new(r.GetInt64(0),r.IsDBNull(1)?null:r.GetInt64(1),r.GetString(2),r.GetInt64(3),r.GetInt64(4)));
        return nodes;
    }

    static string CollectionName(string name)=>string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("Ange ett namn.") : name.Trim();

    static void RequireNode(SqliteConnection c,long id)
    {
        using var check=Command(c,"SELECT 1 FROM collection_nodes WHERE id=$p0",id);
        if(check.ExecuteScalar()==null)throw new ArgumentException("Biblioteket eller mappen finns inte längre.");
    }

    public long NewCollection(string name,long? parent=null)
    {
        using var c=Open(); using var tx=c.BeginTransaction();
        Exec(c,CollectionSchema);
        if(parent.HasValue)RequireNode(c,parent.Value);
        using var cmd=Command(c,"INSERT INTO collection_nodes(parent,name) VALUES($p0,$p1) RETURNING id",(object?)parent??DBNull.Value,CollectionName(name));
        long id=(long)cmd.ExecuteScalar()!;
        tx.Commit();return id;
    }

    public void RenameCollection(long id,string name)
    {
        using var c=Open();using var tx=c.BeginTransaction();
        RequireNode(c,id);Exec(c,"UPDATE collection_nodes SET name=$p0 WHERE id=$p1",CollectionName(name),id);tx.Commit();
    }

    public void MoveCollection(long id,long? parent)
    {
        using var c=Open(); using var tx=c.BeginTransaction();
        RequireNode(c,id);
        if(parent is long destination)RequireNode(c,destination);
        object parentValue=(object?)parent??DBNull.Value;
        using var check=Command(c,"""
            WITH RECURSIVE ancestors(id,parent) AS (
              SELECT id,parent FROM collection_nodes WHERE id=$p0 UNION ALL
              SELECT n.id,n.parent FROM collection_nodes n JOIN ancestors a ON n.id=a.parent)
            SELECT 1 FROM ancestors WHERE id=$p1
            """,parentValue,id);
        if(check.ExecuteScalar()!=null)throw new ArgumentException("Välj en mapp utanför det flyttade underträdet.");
        Exec(c,"UPDATE collection_nodes SET parent=$p0 WHERE id=$p1",parentValue,id);tx.Commit();
    }

    public void CollectionFiles(long id,string[] paths,bool add)
    {
        using var c=Open(); using var tx=c.BeginTransaction(); RequireNode(c,id);
        foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
            if(add){
                using var exists=Command(c,"SELECT path FROM songs WHERE path=$p0",path);
                var canonical=exists.ExecuteScalar() as string ?? throw new ArgumentException("Filen finns inte i indexet: "+path);
                Exec(c,"INSERT OR IGNORE INTO collection_links VALUES($p0,$p1)",id,canonical);
            }else {
                using var remove=Command(c,"DELETE FROM collection_links WHERE node=$p0 AND path=$p1",id,path);
                if(remove.ExecuteNonQuery()==0)throw new ArgumentException("Filen saknar en direkt länk i mappen. Välj mappen där länken ligger: "+path);
            }
        }
        tx.Commit();
    }

    public void RemoveCollection(long id,bool allowLinks,bool allowChildren)
    {
        using var c=Open(); using var tx=c.BeginTransaction(); RequireNode(c,id);
        using var children=Command(c,"SELECT 1 FROM collection_nodes WHERE parent=$p0 LIMIT 1",id);
        if(!allowChildren && children.ExecuteScalar()!=null)throw new InvalidOperationException("Mappen innehåller undermappar.");
        using var links=Command(c,"SELECT 1 FROM collection_links WHERE node=$p0 LIMIT 1",id);
        if(!allowLinks && links.ExecuteScalar()!=null)throw new InvalidOperationException("Mappen innehåller fillänkar.");
        Exec(c,"DELETE FROM collection_nodes WHERE id=$p0",id);tx.Commit();
    }
}
