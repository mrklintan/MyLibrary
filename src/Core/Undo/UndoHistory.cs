using Microsoft.Data.Sqlite;
using MyLibrary.App;
using MyLibrary.Data;

namespace MyLibrary.Undo;

/// <summary>One file change in a step. Size and Stamp describe the file where it is now: at NewPath while the change
/// stands and at OldPath once it is undone. A file in the Recycle Bin keeps its size and the time it was sent there.</summary>
public sealed record UndoItem(long Id,string Kind,string OldPath,string NewPath,string Field,string Before,string After,long Size,long Stamp,bool Undone,string? CopyHash=null,string? Memberships=null)
{
    public const string TagKind="tag",MoveKind="move",FolderKind="folder",RecycleKind="recycle",CopyKind="copy",DirKind="dir";

    public static UndoItem Tag(string path,string field,string before,string after,FileVersion version)=>
        new(0,TagKind,path,path,field,before,after,version.Size,version.Stamp,false);
    public static UndoItem Move(string from,string to,FileVersion version)=>
        new(0,MoveKind,from,to,"Sökväg",from,to,version.Size,version.Stamp,false);
    public static UndoItem Folder(string from,string to)=>new(0,FolderKind,from,to,"Mapp",from,to,0,0,false);
    public static UndoItem Recycled(string path,long size,string? memberships=null)=>new(0,RecycleKind,path,path,"Fil",path,"",size,DateTime.UtcNow.Ticks,false,Memberships:memberships);
    public static UndoItem Copy(CopiedFile copy)=>
        new(0,CopyKind,copy.Source,copy.Target,"Fil","",copy.Target,copy.Version.Size,copy.Version.Stamp,false,copy.Hash);
    public static UndoItem Dir(string path)=>new(0,DirKind,path,path,"Mapp","",path,0,0,false);
    /// <summary>A saved cell: a tag item, or a move item for Filnamn and Sökväg.</summary>
    public static UndoItem From(string source,CellChange change)=>change.Field is "Filnamn" or "Sökväg"
        ? Move(source,change.Path,change.Version) : Tag(change.Path,change.Field,change.Before,change.After,change.Version);
}

public sealed record RevertResult(FileVersion? Version,string? CopyTarget=null,string? CopyHash=null,string? Memberships=null);

public sealed record UndoStep(long Id,string Kind,string Title,DateTime Created,int Items,int UndoneCount)
{
    public string Status=>UndoneCount==0?"Utförd":UndoneCount==Items?"Ångrad":"Delvis ångrad";
}

/// <summary>Folders lists renamed folders and Files moved or renamed files as (from, to) so the caller can rebase settings, the tree and the view.</summary>
/// <summary>Folders and Files are the moves made, From → To; Tags are the tag items reverted, so callers can show the restored value.</summary>
public sealed record UndoResult(int Done,IReadOnlyList<FileIssue> Issues,IReadOnlyList<(string From,string To)> Folders,IReadOnlyList<(string From,string To)> Files,
    IReadOnlyList<UndoItem> Tags,IReadOnlyList<CopyConflict> Conflicts);

/// <summary>The undo history in its own SQLite file. Each step is one user action; undo and redo run per item and
/// check the file first, so a file that changed since is skipped and reported.</summary>
public sealed class UndoHistory
{
    public const string FileName="undo.sqlite";
    public string File { get; private set; }

    public UndoHistory(string file)
    {
        File=file;
        using var c=Open();
        Exec(c,"""
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS steps(id INTEGER PRIMARY KEY,kind TEXT NOT NULL,title TEXT NOT NULL,created INTEGER NOT NULL,redo INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS items(id INTEGER PRIMARY KEY,step INTEGER NOT NULL REFERENCES steps(id) ON DELETE CASCADE,
              kind TEXT NOT NULL,old_path TEXT NOT NULL,new_path TEXT NOT NULL,field TEXT NOT NULL,before TEXT NOT NULL,after TEXT NOT NULL,
              size INTEGER NOT NULL,stamp INTEGER NOT NULL,undone INTEGER NOT NULL DEFAULT 0);
            CREATE INDEX IF NOT EXISTS items_step ON items(step,id);
            CREATE TABLE IF NOT EXISTS meta(key TEXT PRIMARY KEY,value TEXT NOT NULL);
            """);
        if(Scalar(c,"SELECT count(*) FROM pragma_table_info('items') WHERE name='copy_hash'")==0)
            Exec(c,"ALTER TABLE items ADD COLUMN copy_hash TEXT");
        if(Scalar(c,"SELECT count(*) FROM pragma_table_info('items') WHERE name='memberships'")==0)
            Exec(c,"ALTER TABLE items ADD COLUMN memberships TEXT");
    }

    SqliteConnection Open()
    {
        var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=File,ForeignKeys=true,DefaultTimeout=15}.ToString());
        c.Open();
        return c;
    }
    static void Exec(SqliteConnection c,string sql,params object[] values){using var cmd=Library.Command(c,sql,values);cmd.ExecuteNonQuery();}
    static long Scalar(SqliteConnection c,string sql,params object[] values){using var cmd=Library.Command(c,sql,values);return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);}

    /// <summary>Starts a step. A new action clears what could be redone.</summary>
    public Recorder Begin(string kind,string title)
    {
        using var c=Open();
        using var tx=c.BeginTransaction();
        Exec(c,"UPDATE steps SET redo=0 WHERE redo<>0");
        Exec(c,"INSERT INTO steps(kind,title,created) VALUES($p0,$p1,$p2)",kind,title,DateTime.UtcNow.Ticks);
        long id=Scalar(c,"SELECT last_insert_rowid()");
        tx.Commit();
        return new(this,id);
    }

    /// <summary>Records a finished action in one call.</summary>
    public void Record(string kind,string title,IEnumerable<UndoItem> items)
    {
        using var recorder=Begin(kind,title);
        foreach(var item in items)recorder.Add(item);
    }

    /// <summary>Collects a step's items and writes them in blocks, so a long run keeps what it did if it stops halfway.</summary>
    public sealed class Recorder(UndoHistory history,long step) : IDisposable
    {
        readonly List<UndoItem> pending=[];
        bool completed;
        public void Add(UndoItem item)
        {
            lock(pending){pending.Add(item);if(pending.Count>=500)Flush();}
        }
        void Flush(){history.Insert(step,pending);pending.Clear();}
        /// <summary>Writes the rest, drops an empty step and prunes. A title set here replaces the one from Begin.</summary>
        public void Complete(string? title=null)
        {
            lock(pending){
                if(completed)return;
                completed=true;
                Flush();
            }
            history.Finish(step,title);
        }
        public void Dispose()=>Complete();
    }

    // A batch item commits together with its index row. Start the step lazily so
    // skipping every file leaves both undo and redo untouched.
    internal static long InsertBatch(SqliteConnection c,long step,UndoItem item)
    {
        if(step==0){
            Exec(c,"UPDATE journal.steps SET redo=0 WHERE redo<>0");
            Exec(c,"INSERT INTO journal.steps(kind,title,created) VALUES('tag','Redigera taggar',$p0)",DateTime.UtcNow.Ticks);
            step=Scalar(c,"SELECT last_insert_rowid()");
        }
        Exec(c,"INSERT INTO journal.items(step,kind,old_path,new_path,field,before,after,size,stamp,memberships) VALUES($p0,'tag',$p1,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",
            step,item.NewPath,item.Field,item.Before,item.After,item.Size,item.Stamp,item.Memberships!);
        return step;
    }

    void Insert(long step,IReadOnlyCollection<UndoItem> items)
    {
        if(items.Count==0)return;
        using var c=Open();
        using var tx=c.BeginTransaction();
        foreach(var i in items)
            Exec(c,"INSERT INTO items(step,kind,old_path,new_path,field,before,after,size,stamp,copy_hash,memberships) VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10)",
                step,i.Kind,i.OldPath,i.NewPath,i.Field,i.Before,i.After,i.Size,i.Stamp,(object?)i.CopyHash??DBNull.Value,(object?)i.Memberships??DBNull.Value);
        tx.Commit();
    }

    void Finish(long step,string? title)
    {
        using(var c=Open()){
            if(title!=null)Exec(c,"UPDATE steps SET title=$p0 WHERE id=$p1",title,step);
            Exec(c,"DELETE FROM steps WHERE id=$p0 AND NOT EXISTS(SELECT 1 FROM items WHERE step=$p0)",step);
        }
        Prune();
    }

    /// <summary>Limits used by <see cref="Prune()"/> after each step; the workspace sets them from Settings.</summary>
    public int Days { get; set; }=7;
    public int Megabytes { get; set; }=500;

    public bool Prune()=>Prune(Days,Megabytes);

    /// <summary>Removes steps older than the day limit, then the oldest while the history is over the size limit. The newest
    /// step always stays. Returns true and compacts the file when something was removed.</summary>
    public bool Prune(int days,int megabytes)
    {
        using var c=Open();
        long newest=Scalar(c,"SELECT coalesce(max(id),0) FROM steps");
        bool removed;
        using(var old=Library.Command(c,"DELETE FROM steps WHERE created<$p0 AND id<>$p1",DateTime.UtcNow.AddDays(-days).Ticks,newest))
            removed=old.ExecuteNonQuery()>0;
        long limit=(long)megabytes*1024*1024;
        while(Used(c)>limit){
            using var oldest=Library.Command(c,"DELETE FROM steps WHERE id=(SELECT min(id) FROM steps) AND id<>$p0",newest);
            if(oldest.ExecuteNonQuery()==0)break;
            removed=true;
        }
        if(removed)Compact(c);
        return removed;
    }
    static long Used(SqliteConnection c)=>(Scalar(c,"PRAGMA page_count")-Scalar(c,"PRAGMA freelist_count"))*Scalar(c,"PRAGMA page_size");
    static void Compact(SqliteConnection c){Exec(c,"VACUUM");Exec(c,"PRAGMA wal_checkpoint(TRUNCATE)");}

    /// <summary>The file's size on disk, including the write-ahead log, and the number of steps.</summary>
    public (long Bytes,int Steps) Size()
    {
        static long Length(string path)=>System.IO.File.Exists(path)?new FileInfo(path).Length:0;
        using var c=Open();
        return (Length(File)+Length(File+"-wal"),(int)Scalar(c,"SELECT count(*) FROM steps"));
    }

    public void Clear()
    {
        using var c=Open();
        Exec(c,"DELETE FROM steps");
        Compact(c);
    }

    public void Remove(long step)
    {
        using var c=Open();
        Exec(c,"DELETE FROM steps WHERE id=$p0",step);
    }

    /// <summary>Moves the history file to another folder. Fails if the folder already has one.</summary>
    public void Move(string folder)
    {
        string target=Path.Combine(Path.GetFullPath(folder),FileName);
        if(target.Equals(Path.GetFullPath(File),StringComparison.OrdinalIgnoreCase))return;
        if(System.IO.File.Exists(target))throw new IOException("Mappen har redan en ångerhistorik: "+target);
        Directory.CreateDirectory(folder);
        using(var c=Open())Exec(c,"PRAGMA wal_checkpoint(TRUNCATE)");
        SqliteConnection.ClearAllPools();
        System.IO.File.Move(File,target);
        foreach(var suffix in new[]{"-wal","-shm"})if(System.IO.File.Exists(File+suffix))System.IO.File.Delete(File+suffix);
        File=target;
    }

    public List<UndoStep> Steps()
    {
        using var c=Open();
        using var cmd=Library.Command(c,"""
            SELECT s.id,s.kind,s.title,s.created,count(i.id),coalesce(sum(i.undone),0) FROM steps s LEFT JOIN items i ON i.step=s.id
            GROUP BY s.id ORDER BY s.id DESC
            """);
        using var r=cmd.ExecuteReader();
        var steps=new List<UndoStep>();
        while(r.Read())steps.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),new DateTime(r.GetInt64(3),DateTimeKind.Utc).ToLocalTime(),r.GetInt32(4),r.GetInt32(5)));
        return steps;
    }

    public List<UndoItem> Items(long step)
    {
        using var c=Open();
        using var cmd=Library.Command(c,"SELECT id,kind,old_path,new_path,field,before,after,size,stamp,undone,copy_hash,memberships FROM items WHERE step=$p0 ORDER BY id",step);
        using var r=cmd.ExecuteReader();
        var items=new List<UndoItem>();
        while(r.Read())items.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),
            r.GetInt64(7),r.GetInt64(8),r.GetInt64(9)!=0,r.IsDBNull(10)?null:r.GetString(10),r.IsDBNull(11)?null:r.GetString(11)));
        return items;
    }

    /// <summary>What Ctrl+Z undoes: the newest step with changes left that has not been undone before. What Ctrl+Y redoes:
    /// the step undone last.</summary>
    public UndoStep? Next(bool redo)
    {
        using var c=Open();
        long id=Scalar(c,redo
            ? "SELECT coalesce((SELECT id FROM steps WHERE redo>0 ORDER BY redo DESC LIMIT 1),0)"
            : "SELECT coalesce((SELECT s.id FROM steps s WHERE s.redo=0 AND EXISTS(SELECT 1 FROM items WHERE step=s.id AND undone=0) ORDER BY s.id DESC LIMIT 1),0)");
        return id==0?null:Steps().FirstOrDefault(s=>s.Id==id);
    }

    /// <summary>Undoes or redoes a step, or only the given items of it. Undo goes newest first, redo in the original order.
    /// Each item is checked and updated on its own; a file that fails is reported and the rest continue.</summary>
    public UndoResult Run(ILibrary db,long step,IReadOnlyCollection<long>? only,bool redo,Action<string> recycle,
        CancellationToken cancel=default,IProgress<int>? progress=null)
    {
        var items=Items(step).Where(i=>i.Undone==redo && (only==null || only.Contains(i.Id))).ToList();
        if(!redo)items.Reverse();
        var issues=new List<FileIssue>();
        var folders=new List<(string,string)>();
        var files=new List<(string,string)>();
        var tags=new List<UndoItem>();
        var conflicts=new List<CopyConflict>();
        var neighbours=new Dictionary<long,FileVersion>();
        int done=0;
        using var c=Open();
        try{
            foreach(var loaded in items){
                cancel.ThrowIfCancellationRequested();
                var item=neighbours.TryGetValue(loaded.Id,out var expected)?loaded with{Size=expected.Size,Stamp=expected.Stamp}:loaded;
                RevertResult change;
                // Only the file and its index row are per-file; a failure writing this history propagates, since later steps would be unsafe.
                try{change=db.Revert(item,redo,recycle);}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or ArgumentException
                    or TagLib.CorruptFileException or TagLib.UnsupportedFormatException or Microsoft.Data.Sqlite.SqliteException){
                    issues.Add(new(redo?item.OldPath:item.NewPath,ex.Message,redo?item.NewPath:item.OldPath));
                    progress?.Report(done+issues.Count);
                    continue;
                }
                var version=change.Version;
                if(change.Memberships!=null)Exec(c,"UPDATE items SET memberships=$p0 WHERE id=$p1",change.Memberships,item.Id);
                if(item.Kind==UndoItem.CopyKind){
                    string target=change.CopyTarget??item.NewPath;
                    if(target!=item.NewPath)conflicts.Add(new(item.OldPath,target));
                    Exec(c,"UPDATE items SET undone=$p0,size=$p1,stamp=$p2,new_path=$p3,after=$p3,copy_hash=$p4 WHERE id=$p5",
                        redo?0:1,version!.Size,version.Stamp,target,change.CopyHash!,item.Id);
                }else Exec(c,"UPDATE items SET undone=$p0,size=$p1,stamp=$p2 WHERE id=$p3",redo?0:1,version?.Size ?? item.Size,version?.Stamp ?? item.Stamp,item.Id);
                // The file now looks as the neighbouring change on the same path expects, so that change gets the new version.
                // That change may be later in this run, e.g. another field of the same file, so it is checked against the new version.
                if(version!=null && item.Kind is UndoItem.TagKind or UndoItem.MoveKind && Scalar(c,redo
                    ? "UPDATE items SET size=$p0,stamp=$p1 WHERE id=(SELECT id FROM items WHERE undone=1 AND old_path=$p2 COLLATE NOCASE AND id>$p3 AND kind IN ('tag','move','copy') ORDER BY id LIMIT 1) RETURNING id"
                    : "UPDATE items SET size=$p0,stamp=$p1 WHERE id=(SELECT id FROM items WHERE undone=0 AND new_path=$p2 COLLATE NOCASE AND id<$p3 AND kind IN ('tag','move','copy') ORDER BY id DESC LIMIT 1) RETURNING id",
                    version.Size,version.Stamp,redo?item.NewPath:item.OldPath,item.Id) is var neighbour and >0)
                    neighbours[neighbour]=version;
                if(item.Kind is UndoItem.FolderKind or UndoItem.MoveKind)
                    (item.Kind==UndoItem.FolderKind?folders:files).Add(redo?(item.OldPath,item.NewPath):(item.NewPath,item.OldPath));
                else if(item.Kind==UndoItem.TagKind)tags.Add(item);
                done++;
                progress?.Report(done+issues.Count);
            }
        }
        finally{
            if(done>0){
                if(redo)Exec(c,"UPDATE steps SET redo=0 WHERE id=$p0",step);
                else Exec(c,"UPDATE steps SET redo=(SELECT max(redo) FROM steps)+1 WHERE id=$p0",step);
            }
        }
        return new(done,issues,folders,files,tags,conflicts);
    }

    /// <summary>Imports Genre Cleanup's former history once, one step per Verkställ. The old table is left untouched.</summary>
    public void ImportGenres(ILibrary db)
    {
        using(var c=Open())if(Scalar(c,"SELECT count(*) FROM meta WHERE key='genre_import'")>0)return;
        foreach(var batch in db.LegacyGenreHistory().GroupBy(row=>row.Batch)){
            var items=batch.Select(row=>UndoItem.Tag(row.Path,"Genre",row.Before,row.After,new(row.Stamp,row.Size))).ToList();
            Record("genre",TagTitle("Genre",items),items);
        }
        using(var c=Open())Exec(c,"INSERT OR REPLACE INTO meta(key,value) VALUES('genre_import',$p0)",DateTime.UtcNow.ToString("o"));
    }

    /// <summary>A step title for tag changes, for example "Ändrade Genre från 'x' till 'y' på 15 filer".</summary>
    public static string TagTitle(string field,IReadOnlyCollection<UndoItem> items)
    {
        var first=items.First();
        if(items.Count==1)return $"Ändrade {field} till '{first.After}' på fil '{first.NewPath}'";
        return items.All(i=>i.Before==first.Before && i.After==first.After)
            ? $"Ändrade {field} från '{first.Before}' till '{first.After}' på {items.Count} filer"
            : $"Ändrade {field} på {items.Count} filer";
    }
}
