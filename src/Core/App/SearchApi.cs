using System.Data;
using System.Text.Json;
using MyLibrary.Data;
using Rule = MyLibrary.Search.Rule;

namespace MyLibrary.App;

public static class SearchApi
{
    private sealed record Request(string Action,string Text,string Folder,bool Recursive,Rule[] Rules,string Database,string? Library=null,long? Node=null,long? Parent=null,string? Name=null,string[]? Paths=null,bool AllowLinks=false,bool AllowChildren=false);
    sealed record RegisteredLibrary(string Name,string Path);

    static List<RegisteredLibrary> ListLibraries(string database)
    {
        var paths=new Library(database).Paths("roots",readOnly:true);
        var names=Settings.Load(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(database))!,"settings.json")).RootNames;
        return paths.Select(p=>new RegisteredLibrary(names.GetValueOrDefault(p,p),p)).ToList();
    }

    static string ResolveLibrary(string database,string selector)
    {
        var libraries=ListLibraries(database);
        var byPath=libraries.Find(l=>string.Equals(l.Path,Path.TrimEndingDirectorySeparator(selector),StringComparison.OrdinalIgnoreCase));
        if(byPath!=null)return byPath.Path;
        var matches=libraries.Where(l=>string.Equals(l.Name,selector,StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count switch {
            1=>matches[0].Path,
            0=>throw new ArgumentException($"Biblioteket '{selector}' finns inte. Lista biblioteken med Get-MyLibraryRoot."),
            _=>throw new ArgumentException($"Flera bibliotek heter '{selector}'. Ange bibliotekets fullständiga sökväg.")
        };
    }

    static object? ResultValue(DataRow row,DataColumn column)
    {
        if(row.IsNull(column))return null;
        var value=row[column];
        return column.ColumnName switch {
            "Ändrad" or "Skapad"=>new DateTime((long)value,DateTimeKind.Utc).ToLocalTime()
                .ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
            "Längd" when (long)value<0=>null,
            _=>value
        };
    }

    public static int Run(TextReader input,TextWriter output,TextWriter error)
    {
        try
        {
            string json=input.ReadToEnd();
            // Windows PowerShell can prefix redirected UTF-8 input with a BOM.
            if(json.StartsWith('\uFEFF'))json=json[1..];
            var request=JsonSerializer.Deserialize<Request>(json) ?? throw new InvalidDataException("Tom sökfråga.");
            if(request.Action=="SetTag"){
                if(request.Paths is not [string path] || request.Name==null || request.Text==null)
                    throw new ArgumentException("Ange fil, taggfält och värde.");
                var edit=new Library(request.Database).SetIndexedTag(Path.GetFullPath(path),request.Name,request.Text);
                output.WriteLine(JsonSerializer.Serialize(edit));
                return 0;
            }
            if(request.Action=="Roots") {
                foreach(var library in ListLibraries(request.Database)) output.WriteLine(JsonSerializer.Serialize(library));
                return 0;
            }
            if(request.Action=="RemoveRoot"){
                var path=ResolveLibrary(request.Database,request.Library??"");
                new Library(request.Database).RemoveRoot(path);return 0;
            }
            if(request.Action.StartsWith("Collection",StringComparison.Ordinal)){
                if(!File.Exists(request.Database))throw new FileNotFoundException("Biblioteksindexet saknas.",request.Database);
                var db=new Library(request.Database);
                long Id()=>request.Node is >0 ? request.Node.Value : throw new ArgumentException("Ange ett giltigt mapp-id.");
                switch(request.Action){
                    case "CollectionList":
                        foreach(var node in db.Collections())output.WriteLine(JsonSerializer.Serialize(node));
                        break;
                    case "CollectionCreate":
                        var created=db.NewCollection(request.Name??"",request.Parent);
                        output.WriteLine(JsonSerializer.Serialize(db.Collections().Single(n=>n.Id==created)));
                        break;
                    case "CollectionRename": db.RenameCollection(Id(),request.Name??"");break;
                    case "CollectionMove": db.MoveCollection(Id(),request.Parent??throw new ArgumentException("Välj målmapp."));break;
                    case "CollectionRemove": db.RemoveCollection(Id(),request.AllowLinks,request.AllowChildren);break;
                    case "CollectionLink": case "CollectionUnlink":
                        db.CollectionFiles(Id(),request.Paths??throw new ArgumentException("Ange filsökväg."),request.Action=="CollectionLink");break;
                    default: throw new ArgumentException("Okänt mappkommando.");
                }
                return 0;
            }
            var rules=request.Rules.ToList();
            foreach (var rule in rules)
            {
                if (rule is null || !MyLibrary.Search.Engine.SearchFields.ContainsKey(rule.Field) ||
                    !MyLibrary.Search.Engine.Modes(rule.Field).Contains(rule.Mode) ||
                    !MyLibrary.Search.Engine.Joins.Contains(rule.Join) || string.IsNullOrWhiteSpace(rule.Value))
                    throw new InvalidDataException("Ogiltigt söksteg. Skapa steget med New-MyLibraryRule.");
            }
            if (!string.IsNullOrWhiteSpace(request.Text)) rules.Add(new("Alla vanliga","Innehåller",request.Text,"OCH"));
            string? root=null;
            if(!string.IsNullOrWhiteSpace(request.Library) && !string.Equals(request.Library,"Alla",StringComparison.OrdinalIgnoreCase))
                root=ResolveLibrary(request.Database,request.Library);
            var folder=request.Folder.Length>0 ? request.Folder : root ?? "";
            bool includeViews=false;
            if(request.Node.HasValue && request.Recursive && File.Exists(request.Database)){
                using var c=new Library(request.Database).Open(true);
                using var schema=Library.Command(c,"SELECT 1 FROM sqlite_master WHERE name='view_placement'");
                includeViews=schema.ExecuteScalar()!=null;
            }
            var query=Library.BuildQuery(folder,request.Recursive,rules,root:root,collection:request.Node,includeNestedViews:includeViews,
                fileDetails:true,includeCreated:true);
            if (request.Action=="Build") output.WriteLine(JsonSerializer.Serialize(query));
            else if (request.Action=="Find") {
                var rows = new Library(request.Database).Query(query);
                foreach(DataRow row in rows.Rows) {
                    var track=rows.Columns.Cast<DataColumn>().ToDictionary(col=>col.ColumnName,col=>ResultValue(row,col));
                    output.WriteLine(JsonSerializer.Serialize(track));
                }
            } else throw new InvalidDataException("Okänt sökkommando.");
            return 0;
        } catch(Exception ex) { error.WriteLine(ex.Message); return 1; }
    }
}

