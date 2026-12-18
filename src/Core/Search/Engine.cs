using System.Globalization;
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
        ["Spårnummer"] = "track", ["Disknummer"] = "disc",
        ["Kompositör"] = "composer",
        ["BPM"] = "bpm", ["Key"] = "musical_key", ["Energi"] = "energy"
    };
    // Extra search fields must not become editable tags or repair fields.
    public static readonly IReadOnlyDictionary<string,string> SearchFields = new Dictionary<string,string>(Fields)
    {
        ["Sökväg"]="songs.path", ["Storlek"]="size", ["Längd"]="duration",
        ["Ändrad"]="stamp", ["Skapad"]="created", ["Läsfel"]="error"
    };

    public static IReadOnlyList<string> Joins { get; }=["OCH","ELLER","INTE"];
    static readonly string[] TextModes=["Innehåller","Innehåller inte","Börjar med","Är exakt"];
    static readonly string[] NumberModes=["Är exakt","Större än","Mindre än"];
    static readonly string[] TagModes=[..TextModes,"Större än","Mindre än"];
    static readonly string[] DateModes=["Är exakt","Nyare än","Äldre än"];
    public static IReadOnlyList<string> Modes(string field)=>field switch {
        "Skapad" or "Ändrad"=>DateModes,
        "Storlek" or "Längd"=>NumberModes,
        "År" or "Spårnummer" or "Disknummer" or "BPM" or "Energi"=>TagModes,
        _=>TextModes
    };

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:feat(?:uring)?\.?|ft\.?|x|&)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Credits();
    [GeneratedRegex(@"[^\p{L}\p{N}]+")] private static partial Regex Gaps();
    public static string Words(string s) => Gaps().Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), " ").Trim();
    public static string Normalize(string s) => Words(Credits().Replace(s, " "));
    [GeneratedRegex("""["“”]([^"“”]+)["“”]""")]
    private static partial Regex QuotedText();
    public static (string FreeText,List<string> Phrases) SplitPhrases(string input)
    {
        var phrases=new List<string>();
        var rest=QuotedText().Replace(input,m=>{
            var phrase=m.Groups[1].Value.Trim();
            if(phrase.Length>0)phrases.Add(phrase);
            return " ";
        });
        return (rest.Trim(),phrases);
    }

    public static bool HasPhrase(string? value,string phrase)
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
            if (!SearchFields.TryGetValue(r.Field, out var col) || string.IsNullOrWhiteSpace(r.Value)) continue;
            if(!Modes(r.Field).Contains(r.Mode))throw new ArgumentException($"Ogiltig jämförelse för {r.Field}.");
            string Param(string v) { args.Add(v); return "$p" + (args.Count - 1); }
            string condition;
            if(IsEmptySearch(r.Field,r.Mode,r.Value)){
                condition=$"trim(coalesce({col},''))=''";
                if(col=="duration")condition=$"({condition} OR duration<0)";
            }
            else if(r.Field=="Sökväg"){
                var value=Param(r.Value.Trim().Replace('/','\\').ToLowerInvariant());
                condition=r.Mode switch {
                    "Är exakt"=>$"fold(songs.path)={value}",
                    "Börjar med"=>$"instr(fold(songs.path),{value})=1",
                    _=>$"instr(fold(songs.path),{value})>0"
                };
            }
            else if(r.Field is "Ändrad" or "Skapad" or "Storlek" or "Längd" || r.Mode is "Större än" or "Mindre än")
                condition=Compare(r,col,Param);
            else condition=MatchText(r,col,Param);
            // Negate the complete predicate, including all words and phrases. INTE joins with AND.
            if((r.Join=="INTE") != (r.Mode=="Innehåller inte"))
                condition=$"NOT COALESCE(({condition}),0)";
            sql = sql == "" ? "(" + condition + ")" : "(" + sql + (r.Join == "ELLER" ? " OR " : " AND ") + "(" + condition + "))";
        }
        return (sql, args);
    }

    [GeneratedRegex(@"^([0-9]+(?:[.,][0-9]+)?)\s*(B|kB|MB|GB)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex SizePattern();

    // Quick search uses Alla vanliga, where Tom is still an ordinary name.
    public static bool SupportsEmpty(string field,string mode)=>
        field!="Alla vanliga" && mode is "Innehåller" or "Innehåller inte" or "Är exakt";

    static bool IsEmptySearch(string field,string mode,string value)=>
        SupportsEmpty(field,mode) && value.Trim().ToUpperInvariant() is "NULL" or "TOM" or "\"\"" or "''";

    public static bool ValidValue(string field,string mode,string value)=>
        !string.IsNullOrWhiteSpace(value) && Modes(field).Contains(mode) &&
        (IsEmptySearch(field,mode,value) || TryRead(field,mode,value,out _));

    static bool TryRead(string field,string mode,string text,out long number)
    {
        number=0;
        text=text.Trim();
        if(field is "Ändrad" or "Skapad"){
            if(!DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
                || date==DateTime.MaxValue.Date)return false;
            number=date.Ticks;
            return true;
        }
        if(field=="Storlek"){
            var match=SizePattern().Match(text);
            if(!match.Success || !decimal.TryParse(match.Groups[1].Value.Replace(',','.'),NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out var amount))return false;
            long scale=match.Groups[2].Value.ToUpperInvariant() switch {
                "B"=>1,"KB"=>1024,"GB"=>1L<<30,_=>1L<<20
            };
            if(amount>long.MaxValue/(decimal)scale)return false;
            number=(long)decimal.Round(amount*scale,0,MidpointRounding.AwayFromZero);
            return true;
        }
        if(field=="Längd" && text.Contains(':')){
            var parts=text.Split(':');
            if(parts.Length is not (2 or 3))return false;
            for(int i=0;i<parts.Length;i++){
                if(!int.TryParse(parts[i],NumberStyles.None,CultureInfo.InvariantCulture,out int part)
                    || (i>0 && (part>59 || parts[i].Length!=2)))return false;
                number=number*60+part;
            }
            return true;
        }
        return field!="Längd" && mode is not ("Större än" or "Mindre än")
            || long.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out number);
    }

    static string Compare(Rule rule,string column,Func<string,string> param)
    {
        if(!TryRead(rule.Field,rule.Mode,rule.Value,out var number))
            throw new ArgumentException($"Ogiltigt värde för {rule.Field}.");
        string Integer(long n)=>"CAST("+param(n.ToString(CultureInfo.InvariantCulture))+" AS INTEGER)";
        if(rule.Field is "Ändrad" or "Skapad"){
            // Convert both local midnights separately, including days when the clocks change.
            var date=new DateTime(number);
            string Midnight(DateTime day)=>Integer(day.ToUniversalTime().Ticks);
            return rule.Mode switch {
                "Äldre än"=>$"{column}<{Midnight(date)}",
                "Nyare än"=>$"{column}>={Midnight(date.AddDays(1))}",
                _=>$"{column}>={Midnight(date)} AND {column}<{Midnight(date.AddDays(1))}"
            };
        }
        string op=rule.Mode switch {"Större än"=>">","Mindre än"=>"<",_=>"="};
        var threshold=Integer(number);
        return rule.Field switch {
            "Längd"=>$"duration>=0 AND duration{op}{threshold}",
            "Storlek"=>$"size{op}{threshold}",
            _=>$"{column}<>'' AND {column} NOT GLOB '*[^0-9]*' AND CAST({column} AS INTEGER){op}{threshold}"
        };
    }

    static string MatchText(Rule r,string col,Func<string,string> Param)
    {
        var (text,phrases)=r.Mode is "Innehåller" or "Innehåller inte"?SplitPhrases(r.Value):(r.Value,new List<string>());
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
        return parts.Count==0?"0":string.Join(" AND ",parts);
    }
    public static string Preview(IEnumerable<Rule> rules)=>Preview(rules,null);

    public static string Preview(IEnumerable<Rule> rules,Func<string,string>? display)
    {
        string s = "";
        foreach (var r in rules)
        {
            var field=display?.Invoke(r.Field)??r.Field;
            var mode=display?.Invoke(r.Mode)??r.Mode.ToUpperInvariant();
            var term = $"[{field}] {mode} '{r.Value.Replace("'", "''")}'";
            if(r.Join=="INTE")term=$"{display?.Invoke("INTE")??"INTE"} ({term})";
            var join=r.Join=="ELLER"?"ELLER":"OCH";
            join=display?.Invoke(join)??join;
            s = s == "" ? term : $"({s} {join} {term})";
        }
        return s;
    }
}

