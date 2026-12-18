using System.Text;
using System.Text.RegularExpressions;

namespace MyLibrary.TagFileNames;

public sealed record RegexTemplate(string Pattern,Dictionary<string,string> Fields,int Folders=0)
{
    public const string Invalid="Ogiltigt reguljärt uttryck.";
    public const string Timeout="Tidsgränsen för regex överskreds.";
    public const string Mapping="Välj olika taggar för grupperna.";
    public Regex Compile()=>new(Pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));

    public string? Error {
        get {
            if(string.IsNullOrEmpty(Pattern) || Fields==null || Folders is <0 or >128)return Invalid;
            Regex regex;
            try{regex=Compile();}catch(ArgumentException){return Invalid;}
            var groups=regex.GetGroupNames().Skip(1).ToHashSet();
            var ids=Fields.Values.Where(id=>id!=TagFields.Ignore).ToArray();
            if(ids.Length==0 || ids.Distinct().Count()!=ids.Length || Fields.Keys.Any(g=>!groups.Contains(g))
                || ids.Any(id=>!TagFields.Tags.Any(t=>t.Id==id)))return Mapping;
            return null;
        }
    }

    public static string Suggest(string group)=>group.ToLowerInvariant() switch{
        "disc" or "disk"=>"disknummer","track"=>"spårnummer","title"=>"titel",
        "year"=>"år","composer"=>"kompositör","comment"=>"kommentar","energy"=>"energi",
        _=>TagFields.Tags.FirstOrDefault(t=>t.Id==group.ToLowerInvariant()).Id??TagFields.Ignore
    };

    public static RegexTemplate From(FileNameTemplate template)
    {
        if(template.MatchError is {} error)throw new ArgumentException(error);
        var pattern=new StringBuilder(@"\A");
        var fields=new Dictionary<string,string>();
        int folders=0;
        foreach(var part in template.Parts){
            if(part.Kind==PartKind.Folder){pattern.Append(@"\\");folders++;continue;}
            if(part.Kind==PartKind.Text){pattern.Append(Regex.Escape(part.Value));continue;}
            if(part.Value==TagFields.Ignore){pattern.Append(@"[^\\]*?");continue;}
            string group=part.Value;
            fields[group]=part.Value;
            pattern.Append(part.Option==""?$@"(?<{group}>[^\\]*?)":NumberPattern.RegexPart(part.Option,group));
        }
        return new(pattern.Append(@"\z").ToString(),fields,folders);
    }

    public string Input(string path)
    {
        string input=Path.GetFileNameWithoutExtension(path);
        for(int i=0;i<Folders;i++){
            path=Path.GetDirectoryName(path)??"";
            string folder=Path.GetFileName(path);
            if(folder.Length==0)return "";
            input=folder+"\\"+input;
        }
        return input;
    }
}
