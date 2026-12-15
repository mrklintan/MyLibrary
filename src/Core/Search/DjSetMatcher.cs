using System.Data;
using System.Globalization;

namespace MyLibrary.Search;

public readonly record struct Camelot(int Number,char Mode)
{
    public static Camelot? Parse(string? text)
    {
        text=text?.Trim().ToUpperInvariant();
        return text is {Length: >=2 and <=3} && text[^1] is 'A' or 'B'
            && int.TryParse(text[..^1],NumberStyles.None,CultureInfo.InvariantCulture,out int n) && n is >=1 and <=12
            ? new(n,text[^1]) : null;
    }
    public Camelot Move(int steps,bool swap) => new((Number-1+steps+12)%12+1,swap?(Mode=='A'?'B':'A'):Mode);
    public override string ToString() => $"{Number}{Mode}";
}

public sealed record MixStyle(string Name,int Rank,bool Basic,bool Swap,params int[] Steps)
{
    public static readonly MixStyle[] All = [
        new("Perfekt match",0,true,false,0), new("Relativ dur/moll",1,true,true,0),
        new("Ett steg ned",2,true,false,-1), new("Ett steg upp",2,true,false,1),
        new("Energy Boost",3,true,false,2), new("Energy Dip",4,false,false,-2),
        new("Diagonal",5,false,true,-1,1), new("Pay Attention Mix",6,false,false,-3),
        new("Jaws Mix",7,false,false,-5)];
    public IEnumerable<Camelot> Targets(Camelot key) => Steps.Select(step=>key.Move(step,Swap));
    public string Rule => string.Join("/",Steps.Select(s=>s.ToString("+0;-0;0"))) + (Swap?" och byt bokstav":" med samma bokstav");
}

// Lets tracks without a valid value for one field through; known values must still match.
public readonly record struct DjSetMissing(bool Bpm=false,bool Key=false,bool Energy=false);

public static class DjSetMatcher
{
    public static decimal Bpm(DataRow row) => decimal.TryParse(row["BPM"].ToString()?.Replace(',','.'),NumberStyles.AllowDecimalPoint,
        CultureInfo.InvariantCulture,out var bpm) && bpm is >0 and <10000 ? bpm : 0;
    public static int Energy(DataRow row) => int.TryParse(row["Energi"].ToString(),out var n) && n is >=1 and <=10 ? n : 0;
    public static string[] Genres(DataRow row) => row["Genre"].ToString()!.Split(" / ",StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    static bool Excluded(DataRow row,DjSetMissing include) =>
        (!include.Key && Camelot.Parse(row["Key"].ToString())==null) || (!include.Bpm && Bpm(row)==0) || (!include.Energy && Energy(row)==0);
    public static DataTable Match(DataTable library,IReadOnlyList<DataRow> set,int tolerance,bool half,
        HashSet<MixStyle> styles,HashSet<int> energies,HashSet<string> genres,out int excluded,DjSetMissing include=default)
    {
        var table=library.Clone();
        table.Columns.Add("Mix-stil");
        table.Columns.Add("BPM-skillnad",typeof(decimal));
        table.Columns.Add("Energiskillnad",typeof(int));
        excluded=0;
        if (set.Count==0) return table;
        var basis=set[^1];
        var key=Camelot.Parse(basis["Key"].ToString());
        var bpm=Bpm(basis);
        int energy=Energy(basis);
        var used=set.Select(r=>r["Sökväg"].ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets=key.HasValue ? styles.SelectMany(s=>s.Targets(key.Value).Select(k=>(k,s))).ToDictionary(x=>x.k,x=>x.s) : [];
        if((key==null && !include.Key) || (bpm==0 && !include.Bpm)) return table;
        // A missing value on either side skips that comparison and leaves its column empty, shown as "–".
        var matches=new List<(DataRow Row,MixStyle? Style,decimal? Delta,int? Energy)>();
        foreach(DataRow row in library.Rows) {
            if(used.Contains(row["Sökväg"].ToString())) continue;
            decimal tempo=Bpm(row);
            var candidate=Camelot.Parse(row["Key"].ToString());
            int level=Energy(row);
            MixStyle? style=null;
            if(key.HasValue && candidate is {} known && !targets.TryGetValue(known,out style)) continue;
            if(level>0 && !energies.Contains(level)) continue;
            if(genres.Count>0 && !Genres(row).Any(genres.Contains)) continue;
            decimal? delta=null;
            if(tempo>0 && bpm>0) {
                decimal best=(tempo-bpm)*100/bpm;
                if(half) {
                    foreach(decimal adjusted in new[]{tempo/2,tempo*2}) {
                        decimal alternative=(adjusted-bpm)*100/bpm;
                        if(Math.Abs(alternative)<Math.Abs(best)) best=alternative;
                    }
                }
                if(Math.Abs(best)>tolerance) continue;
                delta=best;
            }
            // Counted only after the other filters, so the count is what the matching checkbox would add.
            if(Excluded(row,include)) { excluded++; continue; }
            matches.Add((row,style,delta,level>0 && energy>0 ? level-energy : null));
        }
        foreach(var m in matches.OrderBy(m=>m.Style?.Rank ?? int.MaxValue).ThenBy(m=>m.Delta.HasValue ? Math.Abs(m.Delta.Value) : decimal.MaxValue)
            .ThenBy(m=>m.Energy.HasValue ? Math.Abs(m.Energy.Value) : int.MaxValue)) {
            var row=table.Rows.Add(m.Row.ItemArray);
            if(m.Style!=null) row["Mix-stil"]=m.Style.Name;
            if(m.Delta.HasValue) row["BPM-skillnad"]=m.Delta.Value;
            if(m.Energy.HasValue) row["Energiskillnad"]=m.Energy.Value;
        }
        return table;
    }
}
