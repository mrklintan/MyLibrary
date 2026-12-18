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

/// <summary>A saved cell: the file's path and version after the change, which the undo history records.</summary>
public sealed record CellChange(string Path, string Field, string Before, string After, FileVersion Version);

public partial class Library
{
    public static bool Editable(string field) => field == "Sökväg" || (field != "Alla vanliga" && Engine.Fields.ContainsKey(field));

    public static bool Editable(string field,string path)=>Editable(field) && (!Scanner.IsWave(path) || field is "Filnamn" or "Sökväg");

    public sealed record TagEdit(string Path,string Field,string Before,string After,FileVersion Version);

    /// <summary>Writes one tag of an indexed MP3 or AIF. With <paramref name="expected"/> the write fails when the indexed value differs.</summary>
    public TagEdit SetIndexedTag(string path,string field,string value,string? expected=null) =>
        SetIndexedTag(path,field,value,expected,null);

    TagEdit SetIndexedTag(string path,string field,string value,string? expected,Action<Microsoft.Data.Sqlite.SqliteConnection,string>? record) =>
        SetIndexedTags(path,[(field,value,expected)],record==null?null:(c,stored)=>record(c,stored[0]))[0];

    /// <summary>Writes several tags of an indexed MP3 or AIF in one file replacement. A field with an <c>Expected</c> value
    /// fails the whole file when the indexed value differs.</summary>
    public IReadOnlyList<TagEdit> SetIndexedTags(string path,IReadOnlyList<(string Field,string Value,string? Expected)> changes) =>
        SetIndexedTags(path,changes,null);

    IReadOnlyList<TagEdit> SetIndexedTags(string path,IReadOnlyList<(string Field,string Value,string? Expected)> changes,
        Action<Microsoft.Data.Sqlite.SqliteConnection,IReadOnlyList<string>>? record)
    {
        if(!Scanner.Supported(path) || Scanner.IsWave(path) || changes.Any(change=>change.Field is "Filnamn" or "Sökväg" || !Editable(change.Field)))
            throw new ArgumentException("Välj ett ID3-fält på en indexerad MP3- eller AIF-fil.");
        var befores=new List<(string Field,string Expected,string Value)>();
        using(var c=Open(true))
            foreach(var (field,value,expected) in changes){
                using var row=Command(c,$"SELECT {Engine.Fields[field]} FROM songs WHERE path=$p0 AND error=''",path);
                string before=row.ExecuteScalar() as string ?? throw new IOException("Filen saknas i indexet eller har ett läsfel.");
                if(expected!=null && expected!=before)
                    throw new IOException(changes.Count>1?$"{field}: Taggen har ändrats sedan förhandsvisningen.":"Taggen har ändrats sedan förhandsvisningen.");
                befores.Add((field,before,value));
            }
        if(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))throw new IOException("Filen är skrivskyddad.");
        var saved=ReplaceTagFile(path,befores,FileVersion.Read(path),requireIndexed:true,record:record);
        return befores.Select((change,i)=>new TagEdit(path,change.Field,change.Expected,saved.Values[i],saved.Version)).ToList();
    }

    public CellChange EditCell(string path, string field, string before, string after)
    {
        if (!Editable(field,path) || !Scanner.Supported(path)) throw new ArgumentException("Cellen kan inte redigeras.");
        var version = FileVersion.Read(path);
        if (field == "Sökväg")
        {
            var dest=MoveToFolder(path,after);
            return new(dest,field,Path.GetDirectoryName(path)!,Path.GetDirectoryName(dest)!,FileVersion.Read(dest));
        }
        if (field == "Filnamn")
        {
            if (Path.GetFileName(path) != before) throw new IOException("Filnamnet har ändrats.");
            var renamed = Rename(path, after, false);
            return new(renamed, field, before, after, FileVersion.Read(renamed));
        }
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)) throw new IOException("Filen är skrivskyddad.");
        var saved = ReplaceTagFile(path, field, before, version, after);
        return new(path, field, before, saved.Value, saved.Version);
    }

    // Prepare the complete replacement before touching the original. Keep its old bytes
    // until both the filesystem replacement and the SQLite transaction have succeeded.
    (string Value, FileVersion Version) ReplaceTagFile(string path, string field, string expected,
        FileVersion version, string newValue)
    {
        var saved = ReplaceTagFile(path, [(field, expected, newValue)], version);
        return (saved.Values[0], saved.Version);
    }

    (IReadOnlyList<string> Values, FileVersion Version) ReplaceTagFile(string path,
        IReadOnlyList<(string Field, string Expected, string Value)> changes, FileVersion version, bool requireIndexed=false,
        Action<Microsoft.Data.Sqlite.SqliteConnection,IReadOnlyList<string>>? record=null)
    {
        var stage = Path.Combine(Path.GetDirectoryName(path)!, $".mylibrary-{Guid.NewGuid():N}.tmp");
        var columns = changes.Select(change => Engine.Fields[change.Field]).ToArray();
        var mime = "taglib/" + Path.GetExtension(path)[1..].ToLowerInvariant();
        try
        {
            File.Copy(path, stage);
            using (var audio = TagLib.File.Create(stage, mime, TagLib.ReadStyle.None))
            {
                var original = audio.GetTag(TagLib.TagTypes.Id3v2,false) ?? audio.GetTag(TagLib.TagTypes.Id3v1,false);
                if (changes.Any(change => ReadCell(original,change.Field) != change.Expected)) throw new IOException("Taggen har ändrats. Läs om listan.");
                var tag = audio.GetTag(TagLib.TagTypes.Id3v2,true) ?? throw new IOException("Kan inte skapa ID3-taggen.");
                if (original != null && original != tag) original.CopyTo(tag,false);
                foreach (var change in changes) WriteCell(tag,change.Field,change.Value);
                audio.Save();
            }
            string[] stored;
            using (var check = TagLib.File.Create(stage,mime,TagLib.ReadStyle.None))
            {
                var written = check.GetTag(TagLib.TagTypes.Id3v2,false) ?? check.GetTag(TagLib.TagTypes.Id3v1,false);
                stored = changes.Select(change => ReadCell(written,change.Field)).ToArray();
            }
            using var c = Open();
            using var tx = c.BeginTransaction();
            string Columns(string separator, int first) => string.Join(separator, columns.Select((column, i) => $"{column}=$p{first + i}"));
            using var row = Command(c,$"SELECT count(*) FROM songs WHERE path=$p0 AND stamp=$p1 AND size=$p2 AND {Columns(" AND ",3)} AND error=''",
                [path,version.Stamp,version.Size,..changes.Select(change => change.Expected)]);
            if (((long)row.ExecuteScalar()! != 1 && (requireIndexed || ContainsFolder(c,Path.GetDirectoryName(path)!))) || FileVersion.Read(path) != version)
                throw new IOException("Filen eller indexet har ändrats. Läs om listan.");
            var updated=CommitTagFile(path,stage,tx,version,updated=>{
                Exec(c,$"UPDATE songs SET {Columns(",",3)},stamp=$p0,size=$p1 WHERE path=$p2",[updated.Stamp,updated.Size,path,..stored]);
                if (columns.Any(column => column is "artist" or "title" or "album"))
                    Exec(c,"UPDATE songs SET common=norm(name||' '||artist||' '||title||' '||album) WHERE path=$p0",path);
                record?.Invoke(c,stored);
            });
            return (stored,updated);
        }
        finally { File.Delete(stage); }
    }

    static FileVersion CommitTagFile(string path,string stage,
        Microsoft.Data.Sqlite.SqliteTransaction tx,FileVersion expected,Action<FileVersion> update)
    {
        if(FileVersion.Read(path)!=expected)throw new IOException("Filen har ändrats sedan dess.");
        string rollback=stage+".bak";
        File.Replace(stage,path,rollback);
        FileVersion version;
        try{
            version=FileVersion.Read(path);
            update(version);
            tx.Commit();
        }
        catch{File.Replace(rollback,path,null);throw;}
        File.Delete(rollback);
        return version;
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
            "År" => Number(tag.Year), "Genre" => string.Join(" / ",tag.Genres), "Spårnummer" => Number(tag.Track), "Disknummer" => Number(tag.Disc),
            "Kompositör" => string.Join(" / ",tag.Composers), "BPM" => Number(tag.BeatsPerMinute),
            _ => throw new ArgumentException("Okänt taggfält.")
        };
    }

    /// <summary>The value as the tag stores it: numbers lose leading zeros. Throws <see cref="ArgumentException"/> for an invalid value.</summary>
    public static string NormalizeTag(string field,string value)
    {
        if(value.Length==0 || field is not ("År" or "Spårnummer" or "Disknummer" or "BPM" or "Energi"))return value;
        bool number=uint.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var n);
        if(field=="Energi" && (!number || n is <1 or >10))throw new ArgumentException("Energi ska vara ett heltal mellan 1 och 10, eller tomt.");
        if(!number)throw new ArgumentException("Ange ett positivt heltal eller töm fältet.");
        return n.ToString(CultureInfo.InvariantCulture);
    }

    static void WriteCell(TagLib.Tag t,string field,string value)
    {
        value=NormalizeTag(field,value);
        string[] Parts() => value.Length == 0 ? [] : value.Split(" / ",StringSplitOptions.None);
        uint Number() => value.Length == 0 ? 0 : uint.Parse(value,CultureInfo.InvariantCulture);
        switch(field)
        {
            case "Key": t.InitialKey=value; break;
            case "Energi":
                var id3=(TagLib.Id3v2.Tag)t;
                var frames=EnergyFrames(id3).ToArray();
                if (value.Length==0) { foreach(var frame in frames) id3.RemoveFrame(frame); break; }
                var target=frames.FirstOrDefault() ?? TagLib.Id3v2.UserTextInformationFrame.Get(id3,"EnergyLevel",true);
                target.Text=[value];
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
            case "Disknummer": t.Disc = Number(); break;
            case "Kompositör": t.Composers = Parts(); break;
            case "BPM": t.BeatsPerMinute = Number(); break;
            default: throw new ArgumentException("Okänt taggfält.");
        }
    }
}

