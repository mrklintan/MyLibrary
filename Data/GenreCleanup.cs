using MyLibrary.Search;
using MyLibrary.Scanning;

namespace MyLibrary.Data;

public partial class Library
{
    public sealed record GenreTrack(string Path,string Artist,string Title,string Genre);
    public sealed record GenreChange(string Path,string Artist,string Title,string Before,string After,long HistoryId=0,string? Batch=null);
    public sealed record GenreCount(string Name,int Count)
    {
        public override string ToString()=>$"{Name} ({Count:N0})";
    }

    public List<GenreTrack> GenreTracks(SearchQuery? source=null)
    {
        using var c=Open(true);
        using var cmd=Command(c,$"""
            SELECT path,artist,title,genre FROM songs WHERE error='' AND genre<>''
            AND lower(substr(path,-4)) IN ('.mp3','.aif') {(source==null?"":"AND path IN (SELECT Sökväg FROM ("+source.Sql+"))")} ORDER BY artist,title,path
            """);
        if(source!=null)foreach(var pair in source.Parameters)cmd.Parameters.AddWithValue(pair.Key,pair.Value);
        using var r=cmd.ExecuteReader();
        List<GenreTrack> tracks=[];
        while(r.Read())tracks.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3)));
        return tracks;
    }

    static string[] Genres(string value)=>value.Split(" / ",StringSplitOptions.RemoveEmptyEntries);
    public static List<GenreTrack> GenreSources(IEnumerable<GenreTrack> tracks,IEnumerable<string> sources){
        var selected=sources.ToHashSet(StringComparer.Ordinal);
        return tracks.Where(t=>Genres(t.Genre).Any(selected.Contains)).ToList();
    }

    // Check only paths from the selected genres. Force a tag read for a suspected stale result.
    public List<string> CheckGenreFiles(IEnumerable<GenreTrack> tracks,bool force=false)
    {
        using var c=Open();
        List<string> notices=[];
        foreach(var track in tracks){
            try{
                using var tx=c.BeginTransaction();
                using var row=Command(c,"SELECT genre,stamp,size,error FROM songs WHERE path=$p0",track.Path);
                string genre,error;long stamp,size;
                using(var r=row.ExecuteReader()){
                    if(!r.Read()){notices.Add("Filen finns inte längre i indexet: "+track.Path);continue;}
                    genre=r.GetString(0);stamp=r.GetInt64(1);size=r.GetInt64(2);error=r.GetString(3);
                }
                var f=new FileInfo(track.Path);
                try{
                    if(f.Length!=size || force || f.LastWriteTimeUtc.Ticks!=stamp || genre!=track.Genre || error.Length>0){
                        error=Scanner.IndexFile(c,f);
                        using var current=Command(c,"SELECT genre FROM songs WHERE path=$p0",track.Path);
                        genre=(string)current.ExecuteScalar()!;
                    }
                    if(error.Length>0)notices.Add("Kunde inte läsa filen: "+track.Path+" — "+error);
                    else if(genre!=track.Genre)notices.Add("Genren har ändrats: "+track.Path);
                }catch(IOException ex) when(ex is FileNotFoundException or DirectoryNotFoundException){
                    // An offline library is not evidence that its tracks have been removed.
                    using var root=Command(c,"SELECT path FROM roots WHERE under_root($p0,path) ORDER BY length(path) DESC LIMIT 1",track.Path);
                    if(root.ExecuteScalar() is string libraryRoot && Directory.Exists(libraryRoot)){
                        Exec(c,"DELETE FROM songs WHERE path=$p0",track.Path);
                        notices.Add("Filen finns inte: "+track.Path);
                    }else notices.Add("Biblioteket kan inte nås: "+track.Path);
                }
                tx.Commit();
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                notices.Add("Kunde inte kontrollera filen: "+track.Path+" — "+ex.Message);
            }
        }
        return notices;
    }
    public static List<GenreCount> GenreCounts(IEnumerable<GenreTrack> tracks)=>
        tracks.SelectMany(t=>Genres(t.Genre).Distinct(StringComparer.Ordinal)).GroupBy(g=>g,StringComparer.Ordinal)
            .Select(g=>new GenreCount(g.Key,g.Count())).OrderBy(g=>g.Count).ThenBy(g=>g.Name).ToList();

    // One insertion, deletion, substitution or adjacent transposition covers common spelling errors.
    static bool NearSpelling(string a,string b)
    {
        if(a.Length>b.Length)return NearSpelling(b,a);
        if(b.Length-a.Length>1)return false;
        int i=0;
        while(i<a.Length && a[i]==b[i])i++;
        if(i==a.Length)return true;
        if(a.Length<b.Length)return a.AsSpan(i).SequenceEqual(b.AsSpan(i+1));
        if(a.AsSpan(i+1).SequenceEqual(b.AsSpan(i+1)))return true;
        return i+1<a.Length && a[i]==b[i+1] && a[i+1]==b[i] && a.AsSpan(i+2).SequenceEqual(b.AsSpan(i+2));
    }
    public static GenreCount? SuggestGenre(GenreCount source,IEnumerable<GenreCount> genres)
    {
        string words=Engine.Words(source.Name),key=words.Replace(" ","");
        int Rank(GenreCount g){
            string candidate=Engine.Words(g.Name),other=candidate.Replace(" ","");
            if(key==other)return 0;
            if(key.Length>=3 && NearSpelling(key,other))return 1;
            return candidate.Length>=3 && (" "+words+" ").Contains(" "+candidate+" ",StringComparison.Ordinal)?2:3;
        }
        var clean=genres.Where(g=>g.Name==g.Name.Trim()).ToList();
        var trimmed=clean.FirstOrDefault(g=>source.Name!=g.Name && source.Name.Trim()==g.Name);
        if(trimmed!=null)return trimmed;
        return clean.Where(g=>g.Count>source.Count).Select(g=>(Genre:g,Score:Rank(g))).Where(x=>x.Score<3)
            .OrderBy(x=>x.Score).ThenByDescending(x=>x.Genre.Count).ThenBy(x=>x.Genre.Name).Select(x=>x.Genre).FirstOrDefault();
    }
    public static Dictionary<string,GenreCount> GenreSuggestions(List<GenreCount> counts)
    {
        // A spelling error of one character (including a swap) leaves a common deletion key.
        static IEnumerable<string> Keys(string word){
            yield return word;
            for(int i=0;i<word.Length;i++)yield return word.Remove(i,1);
        }
        // Keep unusually long free-text tags available for manual selection.
        var words=counts.Where(g=>g.Name.Length<=128).ToDictionary(g=>g,g=>Engine.Words(g.Name));
        var spellings=words.Keys.SelectMany(g=>Keys(words[g].Replace(" ","")).Distinct().Select(key=>(key,g)))
            .ToLookup(pair=>pair.key,pair=>pair.g);
        var phrases=words.Keys.ToLookup(g=>words[g]);
        Dictionary<string,GenreCount> result=[];
        foreach(var g in words.Keys){
            var candidates=Keys(words[g].Replace(" ","")).SelectMany(key=>spellings[key]).ToHashSet();
            var parts=words[g].Split(' ',StringSplitOptions.RemoveEmptyEntries);
            for(int start=0;start<parts.Length;start++)
                for(int length=1;length<=parts.Length-start;length++)
                    candidates.UnionWith(phrases[string.Join(" ",parts,start,length)]);
            if(SuggestGenre(g,candidates) is {} match)result.Add(g.Name,match);
        }
        return result;
    }
    public static List<GenreChange> PreviewGenres(IEnumerable<GenreTrack> tracks,IEnumerable<string> sources,string target)
    {
        target=target.Trim();
        if(target.Length==0 || target.Contains(" / "))throw new ArgumentException("Välj en enda målgenre.");
        var selected=sources.ToHashSet(StringComparer.Ordinal);
        List<GenreChange> changes=[];
        foreach(var track in tracks){
            var parts=Genres(track.Genre);
            if(!parts.Any(selected.Contains))continue;
            bool hasTarget=false;
            List<string> values=[];
            foreach(string part in parts){
                if(part==target || selected.Contains(part)){
                    if(!hasTarget)values.Add(target);
                    hasTarget=true;
                }else values.Add(part);
            }
            string after=string.Join(" / ",values);
            if(after!=track.Genre)changes.Add(new(track.Path,track.Artist,track.Title,track.Genre,after));
        }
        return changes;
    }

    public List<GenreChange> PreviewGenreUndo(SearchQuery? source=null)
    {
        using var c=Open(true);
        using var cmd=Command(c,$"""
            SELECT h.path,coalesce(s.artist,''),coalesce(s.title,''),h.after,h.before,h.id,h.batch
            FROM genre_history h LEFT JOIN songs s ON s.path=h.path
            WHERE batch=(SELECT batch FROM genre_history {(source==null?"":"WHERE path IN (SELECT Sökväg FROM ("+source.Sql+"))")} ORDER BY id DESC LIMIT 1)
            {(source==null?"":"AND h.path IN (SELECT Sökväg FROM ("+source.Sql+"))")} ORDER BY h.id DESC
            """);
        if(source!=null)foreach(var pair in source.Parameters)cmd.Parameters.AddWithValue(pair.Key,pair.Value);
        using var r=cmd.ExecuteReader();
        List<GenreChange> changes=[];
        while(r.Read())changes.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt64(5),r.GetString(6)));
        return changes;
    }

    public void WriteGenreChange(GenreChange change,string batch)
    {
        SetIndexedTag(change.Path,"Genre",change.After,change.Before,(c,stored)=>{
            if(stored!=change.After)throw new IOException("Filens genre motsvarar inte förhandsvisningen.");
            if(change.HistoryId==0){
                Exec(c,"INSERT INTO genre_history(batch,path,before,after) VALUES($p0,$p1,$p2,$p3)",batch,change.Path,change.Before,stored);
            }else{
                using var remove=Command(c,"DELETE FROM genre_history WHERE id=$p0 AND batch=$p1 AND path=$p2",change.HistoryId,change.Batch!,change.Path);
                if(remove.ExecuteNonQuery()!=1)throw new IOException("Ångringen har redan hanterats.");
            }
        });
    }
}
