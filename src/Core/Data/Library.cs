using Microsoft.Data.Sqlite;
using MyLibrary.Search;
using DataTable = System.Data.DataTable;

namespace MyLibrary.Data;

public partial class Library(string file) : ILibrary
{
    public SqliteConnection Open(bool readOnly = false,bool pooling=true)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling=pooling, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate, ForeignKeys=true, DefaultTimeout = 15 }.ToString());
        c.Open();
        c.CreateFunction<string?,string>("fold",s=>s?.ToLowerInvariant()??"",true);
        c.CreateFunction<string,string,bool>("under_root",UnderRoot,true);
        c.CreateFunction<string?,string>("norm",s=>Engine.Normalize(s??""),true);
        c.CreateFunction<string?,string>("words",s=>Engine.Words(s??""),true);
        c.CreateFunction<string?,string,bool>("phrase",Engine.HasPhrase,true);
        return c;
    }
    public static SqliteCommand Command(SqliteConnection c, string sql, params object[] values)
    {
        var cmd = c.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$p" + i, values[i]);
        return cmd;
    }
    public static void Exec(SqliteConnection c, string sql, params object[] values) { using var cmd = Command(c, sql, values); cmd.ExecuteNonQuery(); }
    public void Init()
    {
        using var c = Open(); Exec(c, """
        PRAGMA journal_mode=WAL;
        CREATE TABLE IF NOT EXISTS roots(path TEXT PRIMARY KEY COLLATE NOCASE);
        CREATE TABLE IF NOT EXISTS folders(path TEXT PRIMARY KEY COLLATE NOCASE,parent TEXT COLLATE NOCASE);
        CREATE TABLE IF NOT EXISTS songs(path TEXT PRIMARY KEY COLLATE NOCASE,dir TEXT COLLATE NOCASE, name TEXT,stamp INTEGER,size INTEGER,
        artist TEXT,title TEXT,album TEXT,albumartist TEXT,comment TEXT,year TEXT,genre TEXT,track TEXT,composer TEXT,bpm TEXT,common TEXT,error TEXT);
        CREATE TABLE IF NOT EXISTS saved_views(id INTEGER PRIMARY KEY,name TEXT NOT NULL COLLATE NOCASE UNIQUE,kind TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS saved_members(view_id INTEGER NOT NULL,path TEXT COLLATE NOCASE NOT NULL,group_no INTEGER NOT NULL,PRIMARY KEY(view_id,path));
        CREATE INDEX IF NOT EXISTS by_member_path ON saved_members(path);
        CREATE TRIGGER IF NOT EXISTS member_delete AFTER DELETE ON songs BEGIN DELETE FROM saved_members WHERE path=OLD.path; END;
        CREATE TRIGGER IF NOT EXISTS member_rename AFTER UPDATE OF path ON songs BEGIN UPDATE saved_members SET path=NEW.path WHERE path=OLD.path; END;
        CREATE INDEX IF NOT EXISTS by_dir ON songs(dir);
        """);
        using var tx = c.BeginTransaction();
        Exec(c,CollectionSchema);
        Exec(c,PlaylistSchema);
        Exec(c,"""
            CREATE TABLE IF NOT EXISTS genre_history(
              id INTEGER PRIMARY KEY,batch TEXT NOT NULL,path TEXT NOT NULL COLLATE NOCASE,
              before TEXT NOT NULL,after TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS genre_history_batch ON genre_history(batch,id);
            CREATE TRIGGER IF NOT EXISTS genre_history_rename AFTER UPDATE OF path ON songs
            BEGIN UPDATE genre_history SET path=new.path WHERE path=old.path; END;
            """);
        Exec(c,"""
            CREATE TABLE IF NOT EXISTS view_placement(
              view_id INTEGER PRIMARY KEY REFERENCES saved_views(id) ON DELETE CASCADE,
              parent INTEGER NOT NULL REFERENCES collection_nodes(id) ON DELETE CASCADE);
            CREATE INDEX IF NOT EXISTS by_view_parent ON view_placement(parent);
            """);
        foreach (var column in new[]{"musical_key","energy","created","duration","disc","track_count","disc_count"})
        {
            using var exists = Command(c,"SELECT count(*) FROM pragma_table_info('songs') WHERE name=$p0",column);
            if ((long)exists.ExecuteScalar()! == 0) Exec(c,$"ALTER TABLE songs ADD COLUMN {column} {(column is "created" or "duration" or "track_count" or "disc_count"?"INTEGER":"TEXT")}");
        }
        // A deleted view's integer id can be reused before a file is restored.
        using var identityColumn=Command(c,"SELECT count(*) FROM pragma_table_info('saved_views') WHERE name='restore_key'");
        if((long)identityColumn.ExecuteScalar()! == 0)Exec(c,"ALTER TABLE saved_views ADD COLUMN restore_key TEXT");
        using var markColumn=Command(c,"SELECT count(*) FROM pragma_table_info('saved_members') WHERE name='marked'");
        if ((long)markColumn.ExecuteScalar()! == 0) Exec(c,"ALTER TABLE saved_members ADD COLUMN marked INTEGER NOT NULL DEFAULT 0");
        Exec(c,"""
            CREATE INDEX IF NOT EXISTS by_duplicate_group ON saved_members(view_id,group_no,path);
            CREATE VIEW IF NOT EXISTS visible_members AS
            SELECT m.* FROM saved_members m WHERE m.group_no=0 OR EXISTS (
              SELECT 1 FROM saved_members peer WHERE peer.view_id=m.view_id AND peer.group_no=m.group_no AND peer.path<>m.path);
            """);
        InstallLinkRecovery(c);
        tx.Commit();
    }
    public List<string> Paths(string table, bool readOnly=false)
    {
        using var c = Open(readOnly); using var cmd = Command(c, table == "roots" ? "SELECT path FROM roots ORDER BY path" : "SELECT path FROM folders ORDER BY path");
        using var r = cmd.ExecuteReader(); var rows = new List<string>(); while (r.Read()) rows.Add(r.GetString(0)); return rows;
    }
    public void AddRoot(string path)
    {
        using var c = Open();
        Exec(c, "INSERT OR IGNORE INTO roots VALUES($p0)", path);
    }
    public bool RemoveRoot(string path)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var remove = Command(c,"DELETE FROM roots WHERE path=$p0",path);
        if (remove.ExecuteNonQuery()==0) return false;


        Exec(c,"""
            DELETE FROM songs WHERE under_root(dir,$p0)
                AND NOT EXISTS (SELECT 1 FROM roots WHERE under_root(songs.dir,roots.path));
            DELETE FROM folders WHERE under_root(path,$p0)
                AND NOT EXISTS (SELECT 1 FROM roots WHERE under_root(folders.path,roots.path));
            """,path);
        tx.Commit();
        return true;
    }

    public static bool UnderRoot(string folder,string root) =>
        folder.Equals(root,StringComparison.OrdinalIgnoreCase) ||
        folder.StartsWith(Prefix(root),StringComparison.OrdinalIgnoreCase);

    public static string Prefix(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    public sealed record SearchQuery(string Sql, Dictionary<string,string> Parameters);

    public static SearchQuery BuildQuery(string dir,bool recursive,IEnumerable<Rule> rules, IReadOnlyCollection<string>? paths=null,long? viewId=null,bool groups=false,bool fileDetails=false,bool media=false,string? root=null,long? collection=null,bool showMissing=false,bool includeNestedViews=true,bool includeCreated=false,IReadOnlyCollection<string>? hiddenRoots=null)
    {
        var (filter, values) = Engine.Compile(rules);
        var parameters = values.Select((value,index)=>(value,index)).ToDictionary(p=>"$p"+p.index,p=>p.value);
        string sql = "SELECT name AS Filnamn,artist AS Artist,title AS Titel,album AS Album,year AS År,genre AS Genre,comment AS Kommentar,albumartist AS Albumartist,track AS Spårnummer,coalesce(disc,'') AS Disknummer,composer AS Kompositör,bpm AS BPM,path AS Sökväg,error AS Läsfel,coalesce(musical_key,'') AS Key,coalesce(energy,'') AS Energi FROM songs WHERE 1=1";
        if(media || fileDetails)sql=sql.Replace(" FROM songs WHERE",", size AS Storlek, duration AS Längd FROM songs WHERE");
        if(fileDetails)sql=sql.Replace(" FROM songs WHERE",", stamp AS Ändrad FROM songs WHERE");
        if(includeCreated)sql=sql.Replace(" FROM songs WHERE",", created AS Skapad FROM songs WHERE");
        if(collection.HasValue){
            string nodes=recursive ? """
                WITH RECURSIVE subtree(id) AS (SELECT $collection UNION ALL
                  SELECT n.id FROM collection_nodes n JOIN subtree s ON n.parent=s.id)
                SELECT id FROM subtree
                """ : "SELECT $collection";
            string members="SELECT path FROM collection_links WHERE node IN ("+nodes+")";
            if(recursive && includeNestedViews)
                members+=" UNION ALL SELECT m.path FROM view_placement p JOIN visible_members m ON p.view_id=m.view_id WHERE p.parent IN ("+nodes+")";
            sql+=" AND songs.path IN ("+members+")";
            parameters["$collection"]=collection.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (viewId.HasValue)
        {
            if (groups) sql=sql.Replace(" FROM songs WHERE",", m.group_no AS Dublettgrupp FROM songs WHERE");
            sql=sql.Replace("FROM songs WHERE","FROM songs JOIN visible_members m ON m.path=songs.path WHERE").Replace("path AS Sökväg","songs.path AS Sökväg");
            sql+=" AND m.view_id=$view";
            parameters["$view"]=viewId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        if (paths != null)
        {
            sql += " AND songs.path IN (SELECT value FROM json_each($paths))";
            parameters["$paths"] = System.Text.Json.JsonSerializer.Serialize(paths);
        }
        if (dir.Length > 0)
        {
            sql += recursive ? " AND (dir=$dir OR substr(dir,1,length($prefix))=$prefix COLLATE NOCASE)" : " AND dir=$dir";
            parameters["$dir"] = dir;
            if (recursive) parameters["$prefix"] = Prefix(dir);
        }
        if(root!=null) {
            sql+=" AND "+RootOwnerCondition;
            parameters["$root"]=root;
        }
        // A shared track remains visible through any other physical root covering it.
        if(hiddenRoots is {Count:>0} && dir.Length==0 && viewId==null && collection==null){
            sql+=" AND EXISTS (SELECT 1 FROM roots r WHERE r.path COLLATE NOCASE NOT IN (SELECT value FROM json_each($hiddenRoots)) AND under_root(songs.dir,r.path))";
            parameters["$hiddenRoots"]=System.Text.Json.JsonSerializer.Serialize(hiddenRoots);
        }
        if (filter.Length > 0) sql += " AND " + filter;
        if(showMissing && collection.HasValue)sql=IncludeMissing(sql);
        return new(sql + (groups?" ORDER BY m.group_no,":" ORDER BY ") + "artist COLLATE NOCASE,title COLLATE NOCASE,name COLLATE NOCASE",parameters);
    }

    public DataTable Query(string dir,bool recursive,IEnumerable<Rule> rules) => Query(BuildQuery(dir,recursive,rules));

    // Snapshot the complete scope once, before the user edits a naming template.
    public void PrepareTrackWidths(DataTable rows,long? playlist)
    {
        using var c=Open(true);
        using var query=Command(c,"""
            SELECT path,albumartist,album,dir,disc,track,track_count FROM songs
            WHERE error='' AND track<>'' AND ($p0=0 OR path IN (SELECT path FROM collection_links WHERE node=$p0))
            """,playlist??0);
        using var reader=query.ExecuteReader();
        var paths=rows.Rows.Cast<System.Data.DataRow>().Select(r=>(string)r["Sökväg"]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var selected=new List<(string Path,string Group,long Total)>();
        var maxima=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        while(reader.Read()){
            string path=reader.GetString(0),album=reader[2].ToString()!,artist=reader[1].ToString()!;
            string group=playlist!=null?"":$"{(album.Length==0 || artist.Length==0?reader[3]:artist)}\0{album}\0{reader[4]}";
            if(!long.TryParse(reader[5].ToString(),out var number))continue;
            maxima[group]=Math.Max(maxima.GetValueOrDefault(group),number);
            if(paths.Contains(path))selected.Add((path,group,reader.IsDBNull(6)?0:reader.GetInt64(6)));
        }
        var widths=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach(var (path,group,total) in selected)
            widths[path]=Math.Max(2,(total>0?total:maxima[group]).ToString().Length);
        rows.ExtendedProperties["TrackWidths"]=widths;
    }

    public DataTable Query(SearchQuery query)
    {
        using var c = Open(readOnly:true);
        using var cmd = c.CreateCommand();
        // A read-only PowerShell client may open an index before the new GUI migrates it.
        using var schema=Command(c,"SELECT name FROM pragma_table_info('songs')");
        var columns=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using(var names=schema.ExecuteReader())while(names.Read())columns.Add(names.GetString(0));
        var missing=new List<string>();
        foreach(var name in new[]{"musical_key","energy","created","duration","disc","track_count","disc_count"})
            if(!columns.Contains(name))missing.Add($"NULL AS {name}");
        cmd.CommandText=missing.Count==0 ? query.Sql
            : $"WITH songs AS (SELECT *, {string.Join(", ",missing)} FROM main.songs) "+query.Sql;
        foreach (var pair in query.Parameters) cmd.Parameters.AddWithValue(pair.Key,pair.Value);
        using var reader=cmd.ExecuteReader();
        var rows=new DataTable();
        // SQLite cannot infer the type of a computed column when the result is empty.
        for (int i=0;i<reader.FieldCount;i++) rows.Columns.Add(reader.GetName(i),reader.GetName(i) is "Dublettgrupp" or "Storlek" or "Längd" or "Ändrad" or "Skapad"?typeof(long):typeof(string));
        var values=new object[reader.FieldCount];
        while(reader.Read()) { reader.GetValues(values); rows.Rows.Add(values); }
        rows.AcceptChanges();
        return rows;
    }
}
