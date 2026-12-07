using System.Text;
using System.Text.RegularExpressions;

namespace MyLibrary.Search;

public record Rule(string Field, string Mode, string Value, string Join);
public static partial class Engine
{
    public static readonly Dictionary<string, string> Fields = new()
    {
        ["Alla vanliga"] = "common",
        ["Filnamn"] = "name",
        ["Artist"] = "artist",
        ["Titel"] = "title",
        ["Album"] = "album",
        ["Albumartist"] = "albumartist",
        ["Kommentar"] = "comment",
        ["År"] = "year",
        ["Genre"] = "genre",
        ["Spårnummer"] = "track",
        ["Kompositör"] = "composer",
        ["BPM"] = "bpm", ["Key"] = "musical_key", ["Energi"] = "energy"
    };
    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:feat(?:uring)?\.?|ft\.?|x|&)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Credits();
    [GeneratedRegex(@"[^\p{L}\p{N}]+")] private static partial Regex Gaps();
    public static string Words(string s) => Gaps().Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), " ").Trim();
    public static string Normalize(string s) => Words(Credits().Replace(s, " "));
    [GeneratedRegex("""["“”]([^"“”]+)["“”]""")]
    private static partial Regex QuotedText();
    internal static (string FreeText,List<string> Phrases) SplitPhrases(string input)
    {
        var phrases=new List<string>();
        var rest=QuotedText().Replace(input,m=>{
            var phrase=m.Groups[1].Value.Trim();
            if(phrase.Length>0)phrases.Add(phrase);
            return " ";
        });
        return (rest.Trim(),phrases);
    }

    internal static bool HasPhrase(string? value,string phrase)
    {
        if(value==null || phrase.Length==0)return false;
        int start=0;
        while((start=value.IndexOf(phrase,start,StringComparison.OrdinalIgnoreCase))>=0){
            int end=start+phrase.Length;
            if((start==0 || !char.IsLetterOrDigit(value[start-1]) || !char.IsLetterOrDigit(phrase[0])) &&
               (end==value.Length || !char.IsLetterOrDigit(value[end]) || !char.IsLetterOrDigit(phrase[^1])))return true;
            start++;
        }
        return false;
    }

    public static (string Sql, List<string> Args) Compile(IEnumerable<Rule> rules)
    {
        var args = new List<string>(); string sql = "";
        foreach (var r in rules)
        {
            if (!Fields.TryGetValue(r.Field, out var col) || string.IsNullOrWhiteSpace(r.Value)) continue;
            string Param(string v) { args.Add(v); return "$p" + (args.Count - 1); }
            var (text,phrases)=r.Mode=="Innehåller"?SplitPhrases(r.Value):(r.Value,new List<string>());
            var parts=new List<string>();
            foreach(var phrase in phrases){
                var parameter=Param(phrase);
                string[] fields=col=="common"?["name","artist","title","album"]:[col];
                parts.Add("("+string.Join(" OR ",fields.Select(f=>$"phrase({f},{parameter})"))+")");
            }
            if(text.Length>0){
                string norm = Normalize(text);
                bool literal = norm.Length == 0;
                if (literal) norm = Words(text);
                string expr = col == "common" && !literal ? "common" : (literal ? "words" : "norm") + "(" + (col == "common" ? "name||' '||artist||' '||title||' '||album" : col) + ")";
                if (literal && norm.Length == 0)
                {
                    expr = col == "common" ? "(name||' '||artist||' '||title||' '||album)" : col;
                    norm = text.Trim();
                }
                if (col=="musical_key")
                {
                    // Preserve the accidental in exact and prefix searches (C and C# are distinct).
                    expr="lower(trim(musical_key))";
                    norm=text.Trim().ToLowerInvariant();
                }
                string part = r.Mode switch
                {
                    "Är exakt" => expr + "=" + Param(norm),
                    "Börjar med" => "instr(" + expr + "," + Param(norm) + ")=1",
                    _ => string.Join(" AND ", norm.Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().Select(t => "instr(" + expr + "," + Param(t) + ")>0"))
                };
                parts.Add(part);
            }
            string condition=parts.Count==0?"0":string.Join(" AND ",parts);
            sql = sql == "" ? "(" + condition + ")" : "(" + sql + (r.Join == "ELLER" ? " OR " : " AND ") + "(" + condition + "))";
        }
        return (sql, args);
    }
    public static string Preview(IEnumerable<Rule> rules)
    {
        string s = "";
        foreach (var r in rules)
        {
            var term = $"[{r.Field}] {r.Mode.ToUpperInvariant()} '{r.Value.Replace("'", "''")}'";
            s = s == "" ? term : $"({s} {r.Join} {term})";
        }
        return s;
    }
}

