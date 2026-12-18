using System.Data;
using System.Text.RegularExpressions;
using MyLibrary.Search;

namespace MyLibrary.Shell.Dialogs;

internal sealed class DuplicateMarks(IEnumerable<string> initial)
{
    readonly HashSet<string> marked=new(initial,StringComparer.OrdinalIgnoreCase);
    public IEnumerable<string> Paths=>marked;
    readonly Stack<(bool Added,string[] Paths)> history=new();
    public bool Contains(string path)=>marked.Contains(path);
    public bool CanUndo=>history.Count>0;
    public int Count=>marked.Count;

    public void Apply(IEnumerable<string> paths,bool add)
    {
        var changed=paths.Where(path=>add?marked.Add(path):marked.Remove(path)).ToArray();
        if(changed.Length>0)history.Push((add,changed));
    }

    public void Undo()
    {
        if(!history.TryPop(out var last))return;
        if(last.Added)marked.ExceptWith(last.Paths);else marked.UnionWith(last.Paths);
    }

    public void Reconcile(IEnumerable<string> remaining)
    {
        var present=remaining.ToHashSet(StringComparer.OrdinalIgnoreCase);
        marked.IntersectWith(present);
        var previous=history.ToArray();
        history.Clear();
        foreach(var step in previous.Reverse()){
            var paths=step.Paths.Where(present.Contains).ToArray();
            if(paths.Length>0)history.Push((step.Added,paths));
        }
    }

    public static List<string> Find(DataTable rows,string field,string pattern,bool regex)
    {
        if(string.IsNullOrWhiteSpace(pattern))return [];
        var expression=regex?new Regex(pattern,RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100)):null;
        var common=field=="Alla vanliga";
        var (rest,phrases)=regex?(pattern,new List<string>()):Engine.SplitPhrases(pattern);
        var words=Engine.Normalize(rest).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var result=new List<string>();
        foreach(DataRow row in rows.Rows){
            string Display(string key)=>row[key] switch {
                long number=>Tracks.MediaColumns.Format(key,number),
                string error when key=="Läsfel"=>UiLabels.Label(error),
                _=>row[key].ToString()!
            };
            var value=common?string.Join(" ",new[]{row["Filnamn"],row["Artist"],row["Titel"],row["Album"]}):Display(field);
            if(phrases.Count>0){
                string[] fields=common?["Filnamn","Artist","Titel","Album"]:[field];
                if(!phrases.All(p=>fields.Any(f=>Engine.HasPhrase(Display(f),p))))continue;
            }
            bool match;
            if(expression!=null)match=expression.IsMatch(value);
            else if(common && words.Length>0){
                var normalized=Engine.Normalize(value);
                match=words.All(w=>normalized.Contains(w,StringComparison.Ordinal));
            }
            else match=value.Contains(rest,StringComparison.OrdinalIgnoreCase);
            if(match)result.Add((string)row["Sökväg"]);
        }
        return result;
    }
}

