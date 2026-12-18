using System.Globalization;

namespace MyLibrary.Data;

public enum BatchAction { Replace, Prepend, Append, Clear }
public enum BatchProblem { ReadOnly, InvalidAction, InvalidNumber, EmptyPart, AboveTotal, DuplicateField }
public sealed record BatchInput(BatchKey Key,BatchAction Action,string? Text=null,bool Selected=true);
public sealed record BatchChange(BatchKey Key,BatchValue? Before,string? After);
public sealed record BatchUpdate(BatchFile File,IReadOnlyList<BatchChange> Changes);
public sealed record BatchTagPlan(int Selected,int Unchanged,int Skipped,IReadOnlyList<BatchUpdate> Updates,
    IReadOnlyDictionary<BatchKey,BatchProblem> Problems)
{
    public int Changed=>Updates.Count;
    public bool Valid=>Problems.Count==0;

    // Null input denotes an untouched editor. Null output is reserved for explicit removal.
    public static BatchTagPlan Calculate(BatchSelection selection,IEnumerable<BatchInput> inputs)
    {
        var fields=selection.Fields.ToDictionary(s=>s.Field.Key,s=>s.Field.Type);
        var problems=new Dictionary<BatchKey,BatchProblem>();
        var active=new Dictionary<BatchKey,BatchInput>();
        foreach(var input in inputs.Where(i=>i.Selected)){
            var key=input.Key;
            if(!active.TryAdd(key,input)){problems[key]=BatchProblem.DuplicateField;continue;}
            if(!fields.TryGetValue(key,out var type) || type==BatchFieldType.ReadOnly){
                problems[key]=BatchProblem.ReadOnly;
                continue;
            }
            if(type!=BatchFieldType.Number)continue;
            if(input.Action is BatchAction.Append or BatchAction.Prepend){problems[key]=BatchProblem.InvalidAction;continue;}
            if(input.Action==BatchAction.Clear || string.IsNullOrEmpty(input.Text))continue;
            try{
                string name=key.Name is BatchTags.Tracks or BatchTags.Discs?"Spårnummer":key.Name;
                string value=Library.NormalizeTag(name,input.Text);
                if(value=="0" || name=="År" && value.Length>4)problems[key]=BatchProblem.InvalidNumber;
                else active[key]=input with{Text=value};
            }
            catch(ArgumentException){problems[key]=BatchProblem.InvalidNumber;}
        }

        int skipped=0;
        var updates=new List<BatchUpdate>();
        foreach(var file in selection.Files){
            if(file.Skip!=BatchSkip.None){skipped++;continue;}
            if(problems.Count!=0)continue;
            var changes=new List<BatchChange>();
            foreach(var (key,input) in active){
                if(input.Action!=BatchAction.Clear && string.IsNullOrEmpty(input.Text))continue;
                var before=file.Values.GetValueOrDefault(key);
                string old=before?.Text??"";
                bool multi=fields[key]==BatchFieldType.MultiText;
                string? after=input.Action switch{
                    BatchAction.Clear=>null,
                    BatchAction.Replace=>input.Text,
                    BatchAction.Prepend or BatchAction.Append=>Join(old,input.Text!,input.Action,multi),
                    _=>throw new ArgumentOutOfRangeException(nameof(inputs))
                };
                if(after==old || after==null && old.Length==0 && (before==null || key.Frame==""))continue;
                if(multi && after!=null && after.Split(Separator).Any(string.IsNullOrWhiteSpace)){
                    problems[key]=BatchProblem.EmptyPart;
                    continue;
                }
                changes.Add(new(key,before,after));
            }
            if(changes.Count==0)continue;
            CheckPair("Spårnummer",BatchTags.Tracks);
            CheckPair("Disknummer",BatchTags.Discs);
            updates.Add(new(file,changes));

            void CheckPair(string number,string total)
            {
                var numberKey=new BatchKey(number);
                var totalKey=new BatchKey(total);
                var n=changes.Find(c=>c.Key==numberKey);
                var t=changes.Find(c=>c.Key==totalKey);
                if(n==null && t==null)return;
                string? part=n==null?file.Values.GetValueOrDefault(numberKey)?.Text:n.After;
                string? count=t==null?file.Values.GetValueOrDefault(totalKey)?.Text:t.After;
                if(uint.TryParse(part,NumberStyles.None,CultureInfo.InvariantCulture,out var a)
                    && uint.TryParse(count,NumberStyles.None,CultureInfo.InvariantCulture,out var b) && a>b)
                    problems[n!=null?numberKey:totalKey]=BatchProblem.AboveTotal;
            }
        }
        // Invalid input blocks the entire operation, including changes calculated for earlier files.
        if(problems.Count!=0)updates.Clear();
        return new(active.Count,selection.Files.Count-skipped-updates.Count,skipped,updates,problems);
    }

    const string Separator=" / ";
    static string Join(string old,string text,BatchAction action,bool multi)
    {
        bool prepend=action==BatchAction.Prepend;
        if(multi){
            if(text.StartsWith(Separator,StringComparison.Ordinal)){
                if(old.Length==0)return text[Separator.Length..];
                if(prepend)return text[Separator.Length..]+Separator+old;
            }
            if(old.Length==0 && prepend && text.EndsWith(Separator,StringComparison.Ordinal))
                return text[..^Separator.Length];
        }
        return prepend?text+old:old+text;
    }
}
