using System.ComponentModel;

namespace MyLibrary.TagFileNames;

/// <summary>A file to name. <paramref name="Tags"/> is keyed by field id; Nr, Filnamn and Spellista come from the planner.</summary>
public sealed record TagFileSource(string Path,int Number,IReadOnlyDictionary<string,string?> Tags,int TrackWidth=2);

/// <summary>A planned target relative to the caller's base folder, with notes on adjusted names, or the reason the file is skipped.</summary>
public sealed record TagFilePlan(TagFileSource Source,string? RelativePath,IReadOnlyList<string> Notes,string? Error,bool NameConflict=false);

/// <summary>The outcome of one file: its actual full target, or why it was not copied or renamed.</summary>
public sealed record TagFileResult(TagFileSource Source,string? Target,string? Error);

/// <summary>Creates a copy under the caller's base folder and never overwrites. The source is left untouched.</summary>
public interface ITagFileCopier
{
    bool Occupied(string source,string relativePath);
    string Copy(string source,string relativePath);
}

/// <summary>Renames or moves an existing file under the caller's base folder and keeps the library's references.</summary>
public interface ITagFileRenamer
{
    bool Occupied(string source,string relativePath);
    string Rename(string source,string relativePath);
}

/// <summary>Tag to file: plans names from a template and runs the plan as copies or renames.</summary>
public static class TagToFile
{
    /// <summary>Plans every source in order without touching any file. <paramref name="occupied"/> tells whether
    /// another file or folder already holds a relative target; the source itself never counts. With <paramref name="ownFolder"/>
    /// each target is relative to its source's folder, so only names in the same folder collide.</summary>
    public static IReadOnlyList<TagFilePlan> Plan(FileNameTemplate template,IReadOnlyList<TagFileSource> sources,int count,string? playlist,
        Func<string,string,bool> occupied,bool ownFolder=false)
    {
        if(template.Error is {} error)throw new ArgumentException(error,nameof(template));
        var segments=template.Segments();
        int digits=Math.Max(count,1).ToString().Length;
        var planned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var plans=new List<TagFilePlan>();
        foreach(var source in sources){
            string? Value(TemplatePart part)
            {
                string id=part.Value;
                if(TagFields.Numeric(id)){
                    string? raw=id==TagFields.Number?source.Number.ToString():source.Tags.GetValueOrDefault(id);
                    int width=int.TryParse(part.Option,out int chosen)?chosen:id switch{
                        TagFields.Number=>digits,"spårnummer"=>source.TrackWidth,_=>1};
                    return uint.TryParse(raw,out var number) && number>0?number.ToString().PadLeft(width,'0'):null;
                }
                return id switch{
                TagFields.FileName=>Path.GetFileNameWithoutExtension(source.Path),
                TagFields.Playlist=>playlist,
                _=>source.Tags.GetValueOrDefault(id)};
            }
            var notes=new List<string>();
            var folders=new List<string>();
            string? failure=null;
            foreach(var segment in segments.Take(segments.Count-1)){
                var missing=new List<string>();
                string raw=Build(segment,Value,missing),folder=FileNames.Trim(raw);
                if(raw.Trim() is "." or "..")failure??=$"Undermappen blir \"{raw.Trim()}\", som inte är ett giltigt mappnamn.";
                else if(folder.Length==0)failure??=missing.Count>0?string.Join(", ",missing)+" saknas för undermappen.":"Undermappen får inget giltigt namn.";
                Missing(notes,missing);
                if(FileNames.Reserved(folder)){folder="_"+folder;notes.Add("Reserverat Windows-namn på mappen fick _ framför.");}
                folder=FileNames.Fit(folder,"",out bool cut);
                if(cut)notes.Add($"Mappnamnet kortades till {FileNames.MaxLength} tecken.");
                folders.Add(folder);
            }
            var missingInName=new List<string>();
            string stem=FileNames.Trim(Build(segments[^1],Value,missingInName)),extension=Path.GetExtension(source.Path);
            Missing(notes,missingInName);
            if(stem.Length==0){
                stem=FileNames.Trim(FileNames.Replace(Path.GetFileNameWithoutExtension(source.Path)));
                if(stem.Length==0)failure??="Mallen gav inget namn och originalnamnet är inte heller giltigt.";
                else notes.Add("Mallen gav inget namn, så originalnamnet användes.");
            }
            if(failure!=null){plans.Add(new(source,null,notes,failure));continue;}
            if(FileNames.Reserved(stem+extension)){stem="_"+stem;notes.Add("Reserverat Windows-namn fick _ framför.");}
            string name=FileNames.Fit(stem,extension,out bool shortened),relative=Path.Combine([..folders,name]);
            if(shortened)notes.Add($"Namnet kortades till {FileNames.MaxLength} tecken.");
            int number=1;
            string Key()=>ownFolder?Path.Combine(Path.GetDirectoryName(source.Path)!,relative):relative;
            while(planned.Contains(Key())||occupied(source.Path,relative))relative=Path.Combine([..folders,FileNames.Suffixed(name,++number)]);
            if(number>1)notes.Add($"Namnet fanns redan och fick tillägget ({number}).");
            planned.Add(Key());
            plans.Add(new(source,relative,notes,null,number>1));
        }
        return plans;
    }

    public static IReadOnlyList<TagFileResult> Copy(IReadOnlyList<TagFilePlan> plans,ITagFileCopier copier)=>Run(plans,copier.Copy);

    /// <summary>Renames in plan order. <paramref name="progress"/> gets the number of handled plans after each one.</summary>
    public static IReadOnlyList<TagFileResult> Rename(IReadOnlyList<TagFilePlan> plans,ITagFileRenamer renamer,IProgress<int>? progress=null)=>
        Run(plans,renamer.Rename,progress);

    static IReadOnlyList<TagFileResult> Run(IReadOnlyList<TagFilePlan> plans,Func<string,string,string> apply,IProgress<int>? progress=null)=>
        plans.Select((plan,index)=>{var result=Apply(plan,apply);progress?.Report(index+1);return result;}).ToList();

    static TagFileResult Apply(TagFilePlan plan,Func<string,string,string> apply)
    {
        if(plan.Error!=null)return new(plan.Source,null,plan.Error);
        try{return new(plan.Source,apply(plan.Source.Path,plan.RelativePath!),null);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or Win32Exception){return new(plan.Source,null,ex.Message);}
    }

    static void Missing(List<string> notes,List<string> missing)
    {
        foreach(var name in missing)if(!notes.Contains(name+" saknas och utelämnades."))notes.Add(name+" saknas och utelämnades.");
    }

    // A missing field is dropped with the separator text next to it, so "01 - <Artist> - Intro" becomes "01 - Intro".
    // Separators inside tag values and other literal text are left as they are.
    static string Build(IReadOnlyList<TemplatePart> segment,Func<TemplatePart,string?> value,List<string> missing)
    {
        var items=new List<(bool Text,string? Value)>();
        foreach(var part in segment){
            if(part.Kind==PartKind.Text){items.Add((true,part.Value));continue;}
            string? text=value(part);
            if(string.IsNullOrWhiteSpace(text)){missing.Add(TagFields.Name(part.Value)!);items.Add((false,null));}
            else items.Add((false,FileNames.Replace(text.Trim())));
        }
        bool Separator(int i)=>i>=0 && i<items.Count && items[i].Text && items[i].Value!.All(c=>char.IsWhiteSpace(c)||char.IsPunctuation(c)||char.IsSymbol(c));
        for(int i=0;i<items.Count;){
            if(items[i].Value!=null){i++;continue;}
            int first=i,last=i;
            if(i==0){if(Separator(1))last=1;}
            else if(i==items.Count-1){if(Separator(i-1))first=i-1;}
            else if(Separator(i-1)&&Separator(i+1)){
                last=i+1;
                if(items[i-1].Value!.Trim()!=items[i+1].Value!.Trim())first=i-1;
            }
            items.RemoveRange(first,last-first+1);
            i=first;
        }
        return string.Concat(items.Select(item=>item.Value));
    }
}
