using System.Globalization;
using MyLibrary.Search;
using MyLibrary.Scanning;

namespace MyLibrary.Data;

public sealed record FileVersion(long Stamp, long Size)
{
    public static FileVersion Read(string path)
    {
        var file = new FileInfo(path);
        return new(file.LastWriteTimeUtc.Ticks, file.Length);
    }
}

public sealed record CellChange(string Path, string Field, string Before, string After,
    FileVersion Version, string? Backup, string? SavedHash = null) : IDisposable
{
    public void Dispose() { if (Backup != null) File.Delete(Backup); }
}

public partial class Library
{
    public static bool Editable(string field) => field == "Sökväg" || (field != "Alla vanliga" && Engine.Fields.ContainsKey(field));

    public static bool Editable(string field,string path)=>Editable(field) && (!Scanner.IsWave(path) || field is "Filnamn" or "Sökväg");

    public sealed record TagEdit(string Path,string Field,string Before,string After);

    public TagEdit SetIndexedTag(string path,string field,string value) =>
        SetIndexedTag(path,field,value,null,null);

    TagEdit SetIndexedTag(string path,string field,string value,string? expected,Action<Microsoft.Data.Sqlite.SqliteConnection,string>? record)
    {
        if(!Scanner.Supported(path) || Scanner.IsWave(path) || field is "Filnamn" or "Sökväg" || !Editable(field))
            throw new ArgumentException("Välj ett ID3-fält på en indexerad MP3- eller AIF-fil.");
        using(var c=Open(true)){
            using var row=Command(c,$"SELECT {Engine.Fields[field]} FROM songs WHERE path=$p0 AND error=''",path);
            string before=row.ExecuteScalar() as string ?? throw new IOException("Filen saknas i indexet eller har ett läsfel.");
            if(expected!=null && expected!=before)throw new IOException("Taggen har ändrats sedan förhandsvisningen.");
            expected=before;
        }
        if(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))throw new IOException("Filen är skrivskyddad.");
        var saved=ReplaceTagFile(path,field,expected,FileVersion.Read(path),path,value,requireIndexed:true,record:record);
        return new(path,field,expected,saved.Value);
    }

    public CellChange EditCell(string path, string field, string before, string after)
    {
        if (!Editable(field,path) || !Scanner.Supported(path)) throw new ArgumentException("Cellen kan inte redigeras.");
        var version = FileVersion.Read(path);
        if (field == "Sökväg")
        {
            var dest=MoveToFolder(path,after);
            return new(dest,field,Path.GetDirectoryName(path)!,Path.GetDirectoryName(dest)!,FileVersion.Read(dest),null);
        }
        if (field == "Filnamn")
        {
            if (Path.GetFileName(path) != before) throw new IOException("Filnamnet har ändrats.");
            return new(Rename(path, after, false), field, before, after, version, null);
        }
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) throw new IOException("Filen är skrivskyddad.");
        string backup = Path.GetTempFileName();
        bool retain = false;
        try
        {
            File.Copy(path, backup, true);
            var saved = ReplaceTagFile(path, field, before, version, backup, after);
            retain = true;
            return new(path, field, before, saved.Value, saved.Version, backup, saved.Hash);
        }
        finally { if (!retain) File.Delete(backup); }
    }

    public string UndoCell(CellChange change)
    {
        if (FileVersion.Read(change.Path) != change.Version)
            throw new IOException("Filen har ändrats sedan redigeringen. Ångringen avbröts.");
        if (change.Field == "Sökväg") return MoveToFolder(change.Path,change.Before);
        if (change.Field == "Filnamn") return Rename(change.Path, change.Before, false);
        ReplaceTagFile(change.Path, change.Field, change.After, change.Version, change.Backup!, null, change.SavedHash);
        return change.Path;
    }

    // Prepare the complete replacement before touching the original. Keep its old bytes
    // until both the filesystem replacement and the SQLite transaction have succeeded.
    (string Value, FileVersion Version,string? Hash) ReplaceTagFile(string path, string field, string expected,
        FileVersion version, string source, string? newValue, string? expectedHash=null,bool requireIndexed=false,
        Action<Microsoft.Data.Sqlite.SqliteConnection,string>? record=null)
    {
        var stage = Path.Combine(Path.GetDirectoryName(path)!, $".mylibrary-{Guid.NewGuid():N}.tmp");
        var rollback = stage + ".bak";
        var column = Engine.Fields[field];
        var mime = "taglib/" + Path.GetExtension(path)[1..].ToLowerInvariant();
        try
        {
            File.Copy(source, stage);
            if (newValue != null)
            {
                using var audio = TagLib.File.Create(stage, mime, TagLib.ReadStyle.None);
                var original = audio.GetTag(TagLib.TagTypes.Id3v2,false) ?? audio.GetTag(TagLib.TagTypes.Id3v1,false);
                if (ReadCell(original,field) != expected) throw new IOException("Taggen har ändrats. Läs om listan.");
                var tag = audio.GetTag(TagLib.TagTypes.Id3v2,true) ?? throw new IOException("Kan inte skapa ID3-taggen.");
                if (original != null && original != tag) original.CopyTo(tag,false);
                WriteCell(tag,field,newValue);
                audio.Save();
            }
            string stored;
            using (var check = TagLib.File.Create(stage,mime,TagLib.ReadStyle.None))
                stored = ReadCell(check.GetTag(TagLib.TagTypes.Id3v2,false) ?? check.GetTag(TagLib.TagTypes.Id3v1,false),field);
            using var c = Open();
            using var tx = c.BeginTransaction();
            using var row = Command(c,$"SELECT count(*) FROM songs WHERE path=$p0 AND stamp=$p1 AND size=$p2 AND {column}=$p3 AND error=''",path,version.Stamp,version.Size,expected);
            if (((long)row.ExecuteScalar()! != 1 && (requireIndexed || ContainsFolder(c,Path.GetDirectoryName(path)!))) || FileVersion.Read(path) != version)
                throw new IOException("Filen eller indexet har ändrats. Läs om listan.");
            static string Digest(string file)
            {
                using var bytes=File.OpenRead(file);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            }
            if(expectedHash!=null && Digest(path)!=expectedHash)
                throw new IOException("Filen har ändrats sedan redigeringen. Ångringen avbröts.");
            string? hash=newValue!=null && !requireIndexed ? Digest(stage) : null;
            File.Replace(stage,path,rollback);
            FileVersion updated;
            try
            {
                updated = FileVersion.Read(path);
                Exec(c,$"UPDATE songs SET {column}=$p0,stamp=$p1,size=$p2 WHERE path=$p3",stored,updated.Stamp,updated.Size,path);
                if (column is "artist" or "title" or "album")
                    Exec(c,"UPDATE songs SET common=norm(name||' '||artist||' '||title||' '||album) WHERE path=$p0",path);
                record?.Invoke(c,stored);
                tx.Commit();
            }
            catch { File.Replace(rollback,path,null); throw; }
            File.Delete(rollback);
            return (stored,updated,hash);
        }
        finally { File.Delete(stage); }
    }

    static IEnumerable<TagLib.Id3v2.UserTextInformationFrame> EnergyFrames(TagLib.Id3v2.Tag tag) =>
        tag.GetFrames<TagLib.Id3v2.UserTextInformationFrame>()
           .Where(f=>string.Equals(f.Description,"EnergyLevel",StringComparison.OrdinalIgnoreCase));

    internal static string ReadCell(TagLib.Tag? tag,string field)
    {
        if (tag == null) return "";
        static string Number(uint n) => n == 0 ? "" : n.ToString(CultureInfo.InvariantCulture);
        return field switch {
            "Key" => tag.InitialKey ?? "",
            "Energi" => tag is TagLib.Id3v2.Tag id3 ? EnergyFrames(id3).FirstOrDefault()?.Text.FirstOrDefault() ?? "" : "",
            "Artist" => string.Join(" / ",tag.Performers), "Titel" => tag.Title ?? "", "Album" => tag.Album ?? "",
            "Albumartist" => string.Join(" / ",tag.AlbumArtists), "Kommentar" => tag.Comment ?? "",
            "År" => Number(tag.Year), "Genre" => string.Join(" / ",tag.Genres), "Spårnummer" => Number(tag.Track),
            "Kompositör" => string.Join(" / ",tag.Composers), "BPM" => Number(tag.BeatsPerMinute),
            _ => throw new ArgumentException("Okänt taggfält.")
        };
    }

    static void WriteCell(TagLib.Tag t,string field,string value)
    {
        string[] Parts() => value.Length == 0 ? [] : value.Split(" / ",StringSplitOptions.None);
        uint Number() => value.Length == 0 ? 0 : uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var n)
            ? n : throw new ArgumentException("Ange ett positivt heltal eller töm fältet.");
        switch(field)
        {
            case "Key": t.InitialKey=value; break;
            case "Energi":
                var id3=(TagLib.Id3v2.Tag)t;
                var frames=EnergyFrames(id3).ToArray();
                if (value.Length==0) { foreach(var frame in frames) id3.RemoveFrame(frame); break; }
                if (!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int energy) || energy is <1 or >10)
                    throw new ArgumentException("Energi ska vara ett heltal mellan 1 och 10, eller tomt.");
                var target=frames.FirstOrDefault() ?? TagLib.Id3v2.UserTextInformationFrame.Get(id3,"EnergyLevel",true);
                target.Text=[energy.ToString(CultureInfo.InvariantCulture)];
                foreach(var duplicate in frames.Skip(1)) id3.RemoveFrame(duplicate);
                break;
            case "Artist": t.Performers = Parts(); break;
            case "Titel": t.Title = value; break;
            case "Album": t.Album = value; break;
            case "Albumartist": t.AlbumArtists = Parts(); break;
            case "Kommentar": t.Comment = value; break;
            case "År": t.Year = Number(); break;
            case "Genre":
                var genres=Parts();
                if(t is TagLib.Id3v2.Tag { Version: 3 } tag && genres.Length>1){
                    // Numeric ID3v1 aliases in a v2.3 TCON can swallow whitespace
                    // from the following genre. Literal names preserve the other values.
                    TagLib.Id3v2.TextInformationFrame.Get(tag,"TCON",true).Text=genres;
                }else t.Genres=genres;
                break;
            case "Spårnummer": t.Track = Number(); break;
            case "Kompositör": t.Composers = Parts(); break;
            case "BPM": t.BeatsPerMinute = Number(); break;
            default: throw new ArgumentException("Okänt taggfält.");
        }
    }
}

