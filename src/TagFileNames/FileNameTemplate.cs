using System.Text;

namespace MyLibrary.TagFileNames;

public enum PartKind { Text, Field, Folder }

/// <summary>One template part: literal text, a field by stable id, or a folder separator.</summary>
public sealed record TemplatePart(PartKind Kind,string Value="",string Option="")
{
    public static readonly TemplatePart Folder=new(PartKind.Folder);
}

/// <summary>The fields a template can use. Ids are stable; names match the library's column names.</summary>
public static class TagFields
{
    public const string Number="nr", FileName="filnamn", Playlist="spellista", Ignore="ignorera";

    /// <summary>The fields of a template that builds names.</summary>
    public static readonly IReadOnlyList<(string Id,string Name)> All=[
        (Number,"Nr"),("artist","Artist"),("titel","Titel"),("album","Album"),("albumartist","Albumartist"),("år","År"),
        ("genre","Genre"),("spårnummer","Spårnummer"),("disknummer","Disknummer"),("kompositör","Kompositör"),("bpm","BPM"),("key","Key"),("energi","Energi"),
        (FileName,"Filnamn"),(Playlist,"Spellista")];

    /// <summary>The fields that are tags of the file.</summary>
    public static readonly IReadOnlyList<(string Id,string Name)> Tags=All.Where(field=>field.Id is not (Number or FileName or Playlist)).ToList();

    /// <summary>The fields of a template that reads a file name: the tags and Ignorera, which skips a part of the name.</summary>
    public static readonly IReadOnlyList<(string Id,string Name)> Match=[..Tags,(Ignore,"Ignorera")];

    public static bool Numeric(string id)=>id is Number or "spårnummer" or "disknummer";
    public static string? Name(string id)=>id==Ignore?"Ignorera":All.FirstOrDefault(field=>field.Id==id).Name;
}

/// <summary>A tag-to-file-name template, stored as <c>%id%</c> fields, <c>%%</c> for a literal percent and <c>\</c> between folders.</summary>
public sealed class FileNameTemplate
{
    public const string Default="%nr% - %artist% - %titel%", ReadDefault="%artist% - %titel%";

    // This marker cannot start a valid legacy template (unknown field).
    const string SpacesPrefix="%:spaces%";
    public bool ReplaceUnderscores { get; set; }
    public RegexTemplate? Regex { get; }
    public FileNameTemplate(RegexTemplate regex)
    {
        Regex=regex;
        Parts=(regex.Fields??new()).Values.Select(id=>new TemplatePart(PartKind.Field,id)).ToList();
    }

    public IReadOnlyList<TemplatePart> Parts { get; }

    public FileNameTemplate(IEnumerable<TemplatePart> parts)
    {
        var merged=new List<TemplatePart>();
        foreach(var part in parts){
            if(part.Kind==PartKind.Text && part.Value.Length==0)continue;
            if(part.Kind==PartKind.Text && merged.LastOrDefault() is {Kind:PartKind.Text} last)merged[^1]=last with {Value=last.Value+part.Value};
            else merged.Add(part);
        }
        Parts=merged;
    }

    /// <summary>Reads a stored template. An unknown field or an unclosed placeholder is a template error.</summary>
    public static FileNameTemplate Parse(string text)
    {
        bool spaces=text.StartsWith(SpacesPrefix,StringComparison.Ordinal);
        var template=ParseBody(spaces?text[SpacesPrefix.Length..]:text);
        template.ReplaceUnderscores=spaces;
        return template;
    }

    static FileNameTemplate ParseBody(string text)
    {
        if(text.StartsWith("regex:",StringComparison.Ordinal)){
            try{return new(System.Text.Json.JsonSerializer.Deserialize<RegexTemplate>(text[6..])??throw new FormatException());}
            catch(System.Text.Json.JsonException ex){throw new FormatException(RegexTemplate.Invalid,ex);}
        }
        var parts=new List<TemplatePart>();
        var literal=new StringBuilder();
        void Flush(){if(literal.Length>0)parts.Add(new(PartKind.Text,literal.ToString()));literal.Clear();}
        for(int i=0;i<text.Length;i++){
            char c=text[i];
            if(c=='\\'){Flush();parts.Add(TemplatePart.Folder);continue;}
            if(c!='%'){literal.Append(c);continue;}
            int end=text.IndexOf('%',i+1);
            if(end<0)throw new FormatException("Platshållaren saknar avslutande %.");
            if(end==i+1){literal.Append('%');i=end;continue;}
            var tokens=text[(i+1)..end].Split(':',2);
            string id=tokens[0];
            if(TagFields.Name(id)==null)throw new FormatException($"Okänt fält: %{id}%.");
            Flush();parts.Add(new(PartKind.Field,id,tokens.Length==2?tokens[1]:""));
            i=end;
        }
        Flush();
        return new(parts);
    }

    public string Format()=>(ReplaceUnderscores?SpacesPrefix:"")+FormatBody();
    string FormatBody()=>Regex!=null?"regex:"+System.Text.Json.JsonSerializer.Serialize(Regex):string.Concat(Parts.Select(part=>part.Kind switch{
        PartKind.Field=>"%"+part.Value+(part.Option==""?"":":"+part.Option)+"%",PartKind.Folder=>"\\",_=>part.Value.Replace("%","%%")}));

    /// <summary>The parts between folder separators; the last segment is the file name.</summary>
    public IReadOnlyList<IReadOnlyList<TemplatePart>> Segments()
    {
        var segments=new List<List<TemplatePart>>{new()};
        foreach(var part in Parts){
            if(part.Kind==PartKind.Folder)segments.Add([]);
            else segments[^1].Add(part);
        }
        return segments;
    }

    /// <summary>Why the template cannot be used, or null. Rejects anything that could leave the chosen base folder.</summary>
    public string? Error
    {
        get
        {
            if(Parts.Count==0)return "Mallen är tom.";
            if(Regex!=null)return RegexTemplate.Invalid;
            foreach(var part in Parts.Where(part=>part.Kind==PartKind.Field)){
                if(part.Option!="" && (!TagFields.Numeric(part.Value) || part.Option is not ("1" or "2" or "3")))return "Ogiltigt nummerformat.";
                if(part.Value==TagFields.Ignore)return "Ignorera kan bara användas i Läs taggar från filnamn.";
                if(TagFields.Name(part.Value)==null)return $"Okänt fält: %{part.Value}%.";
            }
            if(Parts.Any(part=>part.Kind==PartKind.Text && part.Value.IndexOfAny(FileNames.Invalid)>=0))
                return "Mallens text innehåller tecken som inte är tillåtna i filnamn, till exempel : / * ? \" < > |.";
            foreach(var segment in Segments()){
                string text=string.Concat(segment.Select(part=>part.Value));
                if(segment.Count==0 || segment.All(part=>part.Kind==PartKind.Text) && string.IsNullOrWhiteSpace(text))
                    return "Mallen har en tom del. Ta bort extra \\ i början, i slutet eller i följd.";
                if(segment.All(part=>part.Kind==PartKind.Text) && text.Trim() is "." or "..")
                    return "Mappdelarna . och .. är inte tillåtna i mallen.";
            }
            return null;
        }
    }

    /// <summary>Why the template cannot be used to read file names, or null.</summary>
    public string? MatchError
    {
        get
        {
            if(Parts.Count==0)return "Mallen är tom.";
            if(Regex!=null)return Regex.Error;
            foreach(var part in Parts.Where(p=>p.Option!=""))
                if(!TagFields.Numeric(part.Value) || !NumberPattern.Valid(part.Option))return "Ogiltigt nummermönster.";
            var fields=Parts.Where(part=>part.Kind==PartKind.Field).Select(part=>part.Value).ToList();
            if(fields.FirstOrDefault(id=>!TagFields.Match.Any(match=>match.Id==id)) is {} other)
                return $"{TagFields.Name(other)??other} är inte en tagg och kan inte läsas från filnamnet.";
            if(!fields.Any(id=>id!=TagFields.Ignore))return "Lägg till minst ett taggfält.";
            if(fields.Where(id=>id!=TagFields.Ignore).GroupBy(id=>id).FirstOrDefault(group=>group.Count()>1) is {} twice)
                return $"{TagFields.Name(twice.Key)} finns två gånger i mallen.";
            foreach(var segment in Segments()){
                if(segment.Count==0)return "Mallen har en tom del. Ta bort extra \\ i början, i slutet eller i följd.";
                for(int i=1;i<segment.Count;i++)
                    if(segment[i].Kind==PartKind.Field && segment[i-1].Kind==PartKind.Field && segment[i-1].Option=="")
                        return $"Skriv text mellan {TagFields.Name(segment[i-1].Value)} och {TagFields.Name(segment[i].Value)}, så att filnamnet kan delas.";
            }
            return null;
        }
    }
}
