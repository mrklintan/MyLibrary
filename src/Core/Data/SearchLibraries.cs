using Microsoft.Data.Sqlite;

namespace MyLibrary.Data;

public partial class Library
{
    // The temporary table holds one snapshot while the complete folder tree is created.
    static void PrepareSearchPaths(SqliteConnection c) =>
        Exec(c,"CREATE TEMP TABLE search_paths(path TEXT PRIMARY KEY COLLATE NOCASE,dir TEXT COLLATE NOCASE)");

    public long SaveSearchLibrary(SearchQuery query,IReadOnlyDictionary<string,string> labels)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        PrepareSearchPaths(c);
        using var hits=c.CreateCommand();
        hits.CommandText="INSERT INTO search_paths SELECT s.path,s.dir FROM songs s JOIN ("+query.Sql+") q ON q.Sökväg=s.path";
        foreach(var pair in query.Parameters)hits.Parameters.AddWithValue(pair.Key,pair.Value);
        hits.ExecuteNonQuery();
        long id=CreateSearchTree(c,$"Sök {DateTime.Now:yyyy-MM-dd}",null,labels,new(StringComparer.OrdinalIgnoreCase));
        Exec(c,"DROP TABLE temp.search_paths");
        tx.Commit();
        return id;
    }

    public Dictionary<(long View,string Directory),long> MigrateSearchLibraries(IReadOnlyDictionary<string,string> labels)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        List<(long Id,string Name,long? Parent)> searches=[];
        using(var cmd=Command(c,"SELECT v.id,v.name,p.parent FROM saved_views v LEFT JOIN view_placement p ON p.view_id=v.id WHERE v.kind='Sök' ORDER BY v.id"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())searches.Add((r.GetInt64(0),r.GetString(1),r.IsDBNull(2)?null:r.GetInt64(2)));
        Dictionary<(long,string),long> converted=[];
        if(searches.Count>0){
            PrepareSearchPaths(c);
            foreach(var search in searches){
                Exec(c,"INSERT INTO search_paths SELECT m.path,s.dir FROM saved_members m LEFT JOIN songs s ON s.path=m.path WHERE m.view_id=$p0",search.Id);
                var directories=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
                converted[(search.Id,"")]=CreateSearchTree(c,search.Name,search.Parent,labels,directories);
                foreach(var pair in directories)converted[(search.Id,pair.Key)]=pair.Value;
                Exec(c,"DELETE FROM saved_members WHERE view_id=$p0; DELETE FROM saved_views WHERE id=$p0; DELETE FROM search_paths",search.Id);
            }
            Exec(c,"DROP TABLE temp.search_paths");
        }
        tx.Commit();
        return converted;
    }

    static long CreateSearchTree(SqliteConnection c,string name,long? parent,IReadOnlyDictionary<string,string> labels,Dictionary<string,long> directories)
    {
        long Add(long? owner,string basis){
            using var insert=Command(c,"INSERT INTO collection_nodes(parent,name) VALUES($p0,$p1) ON CONFLICT DO NOTHING RETURNING id",(object?)owner??DBNull.Value,basis);
            for(int suffix=2;;suffix++){
                if(insert.ExecuteScalar() is long id)return id;
                insert.Parameters[1].Value=$"{basis} ({suffix})";
            }
        }
        var roots=new List<string>();
        using(var cmd=Command(c,"SELECT path FROM roots ORDER BY length(path) DESC"))
        using(var r=cmd.ExecuteReader())while(r.Read())roots.Add(r.GetString(0));
        long top=Add(parent,name);
        long Folder(string dir,string root){
            if(directories.TryGetValue(dir,out var existing))return existing;
            bool atRoot=dir.Equals(root,StringComparison.OrdinalIgnoreCase);
            long owner=atRoot?top:Folder(Path.GetDirectoryName(dir)!,root);
            return directories[dir]=Add(owner,atRoot?labels.GetValueOrDefault(root,root):Path.GetFileName(dir));
        }
        List<string> dirs=[];
        using(var cmd=Command(c,"SELECT DISTINCT dir FROM search_paths WHERE dir IS NOT NULL ORDER BY dir"))
        using(var r=cmd.ExecuteReader())while(r.Read())dirs.Add(r.GetString(0));
        Exec(c,"CREATE TEMP TABLE search_dirs(dir TEXT PRIMARY KEY COLLATE NOCASE,node INTEGER)");
        foreach(string dir in dirs){
            string? root=roots.FirstOrDefault(r=>UnderRoot(dir,r));
            Exec(c,"INSERT INTO search_dirs VALUES($p0,$p1)",dir,root==null?top:Folder(dir,root));
        }
        Exec(c,"INSERT INTO collection_links SELECT coalesce(d.node,$p0),p.path FROM search_paths p LEFT JOIN search_dirs d USING(dir)",top);
        Exec(c,"DROP TABLE temp.search_dirs");
        return top;
    }
}
