using Microsoft.Data.Sqlite;

namespace MyLibrary.Data;

public partial class Library
{
    internal const string PlaylistSchema="""
        CREATE TABLE IF NOT EXISTS dj_playlists(node INTEGER PRIMARY KEY REFERENCES collection_nodes(id) ON DELETE CASCADE);
        CREATE TABLE IF NOT EXISTS dj_positions(
            node INTEGER NOT NULL, path TEXT NOT NULL COLLATE NOCASE, position INTEGER NOT NULL,
            PRIMARY KEY(node,path), FOREIGN KEY(node,path) REFERENCES collection_links(node,path) ON UPDATE CASCADE ON DELETE CASCADE);
        CREATE INDEX IF NOT EXISTS dj_position_order ON dj_positions(node,position);
        CREATE TRIGGER IF NOT EXISTS append_dj_track AFTER INSERT ON collection_links
        WHEN EXISTS(SELECT 1 FROM dj_playlists WHERE node=new.node) BEGIN
            INSERT INTO dj_positions VALUES(new.node,new.path,(SELECT coalesce(max(position),-1)+1 FROM dj_positions WHERE node=new.node));
        END;
        """;
    public HashSet<long> PlaylistIds()
    {
        using var c=Open(true);
        using var cmd=Command(c,"SELECT node FROM dj_playlists");
        using var r=cmd.ExecuteReader();
        HashSet<long> ids=[];
        while(r.Read())ids.Add(r.GetInt64(0));
        return ids;
    }
    public static SearchQuery InPlaylistOrder(SearchQuery query,long id,bool showNumber=false)
    {
        var parameters=new Dictionary<string,string>(query.Parameters){["$playlist"]=id.ToString(System.Globalization.CultureInfo.InvariantCulture)};
        if(showNumber){
            // Rank the complete set before applying the visible folder/search filter.
            string sql="""
                WITH ranked AS (SELECT path, printf('%0*d',max(4,length(count(*) OVER ())),
                    row_number() OVER (ORDER BY position,path)) AS number FROM dj_positions WHERE node=$playlist)
                SELECT ranked.number AS "#",q.* FROM (
                """ + query.Sql + ") q JOIN ranked ON ranked.path=q.Sökväg ORDER BY ranked.number";
            return new(sql,parameters);
        }
        return new("SELECT q.* FROM ("+query.Sql+") q LEFT JOIN dj_positions p ON p.node=$playlist AND p.path=q.Sökväg ORDER BY p.position IS NULL,p.position,q.Filnamn COLLATE NOCASE",parameters);
    }
    public long SaveDjPlaylist(string name,string[] tracks,long? existing=null,string[]? original=null)
    {
        if((!existing.HasValue && tracks.Length==0) || tracks.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=tracks.Length)
            throw new ArgumentException("En spellista behöver minst en låt och varje låt får förekomma en gång.");
        using var c=Open();using var tx=c.BeginTransaction();
        long id;
        if(existing is long node){
            id=node;
            using var check=Command(c,"SELECT 1 FROM dj_playlists WHERE node=$p0",id);
            if(check.ExecuteScalar()==null)throw new IOException("Spellistan har tagits bort.");
            using var cmd=Command(c,"SELECT path FROM dj_positions WHERE node=$p0 ORDER BY position",id);
            using(var reader=cmd.ExecuteReader()){
                var current=new List<string>();
                while(reader.Read())current.Add(reader.GetString(0));
                if(original==null || !current.SequenceEqual(original,StringComparer.OrdinalIgnoreCase))
                    throw new IOException("Spellistan har ändrats i biblioteket. Öppna den på nytt för att fortsätta.");
            }
        }else{
            using var insert=Command(c,"INSERT INTO collection_nodes(name) VALUES($p0) RETURNING id",CollectionName(name));
            id=(long)insert.ExecuteScalar()!;
            Exec(c,"INSERT INTO dj_playlists VALUES($p0)",id);
        }
        Exec(c,"CREATE TEMP TABLE desired(path TEXT PRIMARY KEY COLLATE NOCASE, position INTEGER NOT NULL)");
        using(var insert=Command(c,"INSERT INTO desired VALUES($p0,$p1)","",0)){
            for(int i=0;i<tracks.Length;i++){
                insert.Parameters[0].Value=tracks[i];insert.Parameters[1].Value=i;insert.ExecuteNonQuery();
            }
        }
        using(var missing=Command(c,"SELECT path FROM desired d WHERE NOT EXISTS(SELECT 1 FROM songs WHERE path=d.path) AND NOT EXISTS(SELECT 1 FROM collection_links WHERE node=$p0 AND path=d.path) LIMIT 1",id))
            if(missing.ExecuteScalar() is string path)throw new IOException("Filen finns inte längre i biblioteket: "+path);
        Exec(c,"DELETE FROM collection_links WHERE node=$p0 AND path NOT IN (SELECT path FROM desired)",id);
        Exec(c,"INSERT OR IGNORE INTO collection_links(node,path) SELECT $p0,path FROM desired",id);
        Exec(c,"UPDATE dj_positions SET position=(SELECT position FROM desired WHERE path=dj_positions.path) WHERE node=$p0",id);
        Exec(c,"DROP TABLE temp.desired");
        tx.Commit();
        return id;
    }
}
