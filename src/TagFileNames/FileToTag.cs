namespace MyLibrary.TagFileNames;

/// <summary>One field read from the name. <paramref name="Value"/> is the normalized new value, or null when the field is
/// missing or invalid and <paramref name="Note"/> says why. A value equal to <paramref name="Old"/> is left unchanged.</summary>
public sealed record ReadField(string Id,string Old,string? Value,string? Note,bool Invalid=false)
{
    public bool Changes=>Value!=null && Value!=Old;
}

/// <summary>The fields read from one file, or why the file is skipped.</summary>
public sealed record FileTagPlan(TagFileSource Source,IReadOnlyList<ReadField> Fields,string? Error)
{
    public bool Changes=>Error==null && Fields.Any(read=>read.Changes);
}

/// <summary>What was written to one file: the number of fields written, or why the file was not written.</summary>
public sealed record FileTagResult(TagFileSource Source,int Written,IReadOnlyList<string> Errors);

/// <summary>File to tag: reads tag values from file and folder names with a template and writes them through the caller.</summary>
public static class FileToTag
{
    public const string NoMatch="Filnamnet följer inte mallen.";
    public const string Ambiguous="Tvetydig: filnamnet kan delas på flera sätt enligt mallen.";

    /// <summary>Reads every source without touching any file. The template's parts match the last parts of the path: the
    /// file name without extension, then the folders above it. The drive is never matched. <paramref name="normalize"/>
    /// gets a field name and a value and returns the value to write, or throws <see cref="ArgumentException"/> when it is invalid.</summary>
    public static IReadOnlyList<FileTagPlan> Plan(FileNameTemplate template,IReadOnlyList<TagFileSource> sources,Func<string,string,string> normalize)
    {
        if(template.MatchError is {} error)throw new ArgumentException(error,nameof(template));
        if(template.Regex is {} expression){
            var regex=expression.Compile();
            var plans=new List<FileTagPlan>();
            foreach(var source in sources){
                try{
                    string input=expression.Input(source.Path);
                    var match=regex.Match(input);
                    if(input.Length==0 || !match.Success || match.Index!=0 || match.Length!=input.Length){
                        plans.Add(new(source,[],NoMatch));continue;
                    }
                    var reads=expression.Fields.Where(pair=>pair.Value!=TagFields.Ignore && match.Groups[pair.Key].Success)
                        .Select(pair=>Read(source,pair.Value,match.Groups[pair.Key].Value,normalize,template.ReplaceUnderscores)).ToList();
                    plans.Add(new(source,reads,null));
                }
                catch(System.Text.RegularExpressions.RegexMatchTimeoutException){
                    return sources.Select(s=>new FileTagPlan(s,[],RegexTemplate.Timeout)).ToList();
                }
            }
            return plans;
        }
        var segments=template.Segments();
        return sources.Select(source=>{
            var names=Names(source.Path);
            if(names.Count<segments.Count)return new FileTagPlan(source,[],NoMatch);
            var values=new Dictionary<string,string>();
            for(int i=0;i<segments.Count;i++){
                var found=new List<Dictionary<string,string>>();
                Match(segments[i],0,names[names.Count-segments.Count+i],0,[],found);
                if(found.Count==0)return new FileTagPlan(source,[],NoMatch);
                if(found.Count>1)return new FileTagPlan(source,[],Ambiguous);
                foreach(var (id,value) in found[0])values[id]=value;
            }
            return new FileTagPlan(source,values.Where(pair=>pair.Key!=TagFields.Ignore).Select(pair=>Read(source,pair.Key,pair.Value,normalize,template.ReplaceUnderscores)).ToList(),null);
        }).ToList();
    }

    /// <summary>Writes the changed fields of every plan in order. <paramref name="write"/> gets the path and all changed fields
    /// of one file, writes them together and returns null or why the file could not be written; a failure never stops the run.</summary>
    public static IReadOnlyList<FileTagResult> Write(IReadOnlyList<FileTagPlan> plans,Func<string,IReadOnlyList<ReadField>,string?> write,IProgress<int>? progress=null)
    {
        var results=new List<FileTagResult>();
        foreach(var plan in plans){
            var fields=plan.Fields.Where(field=>field.Changes).ToList();
            if(plan.Error!=null)results.Add(new(plan.Source,0,[plan.Error]));
            else if(fields.Count==0)results.Add(new(plan.Source,0,[]));
            else results.Add(write(plan.Source.Path,fields) is {} failure?new(plan.Source,0,[failure]):new(plan.Source,fields.Count,[]));
            progress?.Report(results.Count);
        }
        return results;
    }

    static ReadField Read(TagFileSource source,string id,string raw,Func<string,string,string> normalize,bool replaceUnderscores)
    {
        string name=TagFields.Name(id)!,old=source.Tags.GetValueOrDefault(id)??"",text=raw.Trim();
        // Match separators against the original name first. Never invent punctuation from a filename.
        if(replaceUnderscores && text.Contains('_')){
            text=string.Join(" ",text.Split(['_', ' '],StringSplitOptions.RemoveEmptyEntries));
            if(text.Length>0 && !old.Contains('_') && old.IndexOfAny(['&','\'','’','(',')'])>=0){
                string simplified=string.Join(" ",old.Split([' ','&','\'','’','(',')'],StringSplitOptions.RemoveEmptyEntries));
                if(text==simplified)return new(id,old,old,null);
            }
        }
        if(text.Length==0)return new(id,old,null,name+" saknas och lämnas orörd.");
        try{return new(id,old,normalize(name,text),null);}
        catch(ArgumentException ex){return new(id,old,null,$"{name}: {ex.Message}",true);}
    }

    // The file name without extension, then each folder up to the drive, in path order.
    static List<string> Names(string path)
    {
        var names=new List<string>{Path.GetFileNameWithoutExtension(path)};
        for(string? folder=Path.GetDirectoryName(path);folder!=null && Path.GetFileName(folder) is {Length:>0} name;folder=Path.GetDirectoryName(folder))
            names.Insert(0,name);
        return names;
    }

    // Collects up to two ways to split the text; free text is found without regard to case and a field takes the text up
    // to the next free text, or the rest when it is last.
    static void Match(IReadOnlyList<TemplatePart> parts,int index,string text,int at,Dictionary<string,string> values,List<Dictionary<string,string>> found)
    {
        if(found.Count>1)return;
        if(index==parts.Count){if(at==text.Length)found.Add(new(values));return;}
        var part=parts[index];
        if(part.Kind==PartKind.Text){
            if(at+part.Value.Length<=text.Length && string.Compare(text,at,part.Value,0,part.Value.Length,StringComparison.OrdinalIgnoreCase)==0)
                Match(parts,index+1,text,at+part.Value.Length,values,found);
            return;
        }
        if(part.Option!=""){
            foreach(var (end,number) in NumberPattern.Matches(part.Option,text,at)){
                values[part.Value]=number;
                Match(parts,index+1,text,end,values,found);
                values.Remove(part.Value);
                if(found.Count>1)break;
            }
            return;
        }
        if(index==parts.Count-1){
            values[part.Value]=text[at..];
            Match(parts,index+1,text,text.Length,values,found);
            values.Remove(part.Value);
            return;
        }
        string next=parts[index+1].Value;
        for(int end=text.IndexOf(next,at,StringComparison.OrdinalIgnoreCase);end>=0 && found.Count<2;
            end=end+1<=text.Length?text.IndexOf(next,end+1,StringComparison.OrdinalIgnoreCase):-1){
            values[part.Value]=text[at..end];
            Match(parts,index+2,text,end+next.Length,values,found);
            values.Remove(part.Value);
        }
    }
}
