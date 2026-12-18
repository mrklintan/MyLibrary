using MyLibrary.Search;

namespace MyLibrary.Data;

// Navigation keys: a plain path is a folder, "view:<id>|<dir>" a saved view (negative id = collection)
// and "branch:<root>|<dir>" a folder shown under a nested library root.
public static class LibraryScope
{
    public const string ViewPrefix="view:";
    public const string BranchPrefix="branch:";
    public static string ViewKey(long id,string dir="")=>$"{ViewPrefix}{id}|{dir}";
    public static string BranchKey(string root,string dir)=>$"{BranchPrefix}{root}|{dir}";

    public static (long? Id,string Dir) Parse(string key)
    {
        if(key.StartsWith(BranchPrefix,StringComparison.Ordinal))return (null,key[(key.IndexOf('|')+1)..]);
        if(!key.StartsWith(ViewPrefix,StringComparison.Ordinal)) return (null,key);
        var parts=key[ViewPrefix.Length..].Split('|',2);
        return parts.Length==2 && long.TryParse(parts[0],out var id)?(id,parts[1]):(null,"");
    }

    public static string Rebase(string key,string source,string dest)
    {
        if(key.StartsWith(BranchPrefix,StringComparison.Ordinal)){
            var pair=key[BranchPrefix.Length..].Split('|',2);
            return BranchKey(Library.Rebase(pair[0],source,dest),Library.Rebase(pair[1],source,dest));
        }
        var scope=Parse(key);
        return scope.Id is long id ? ViewKey(id,Library.Rebase(scope.Dir,source,dest)) : Library.Rebase(key,source,dest);
    }

    public static bool IsPlaylist(string key,IReadOnlySet<long> playlists)=>Parse(key).Id is <0 and var id && playlists.Contains(-id);

    // The simple search text is added as an "Alla vanliga" rule, the same way the PowerShell module combines -Text with rules.
    public static Library.SearchQuery Query(string key,string text,bool recursive,IEnumerable<Rule> rules,
        IReadOnlySet<long> playlists,IReadOnlySet<long> duplicateViews,IReadOnlyCollection<string>? paths=null,bool showMissing=false,IReadOnlyCollection<string>? hiddenRoots=null)
    {
        var scope=Parse(key);
        var all=rules.ToList();
        if(!string.IsNullOrWhiteSpace(text))all.Add(new("Alla vanliga","Innehåller",text,"OCH"));
        bool playlist=IsPlaylist(key,playlists);
        var request=Library.BuildQuery(scope.Dir,!playlist && recursive,all,paths,scope.Id is >0 ? scope.Id : null,
            scope.Id.HasValue && duplicateViews.Contains(scope.Id.Value),media:true,collection:scope.Id is <0 ? -scope.Id : null,showMissing:showMissing,hiddenRoots:hiddenRoots);
        return playlist ? Library.InPlaylistOrder(request,-scope.Id!.Value,showNumber:true) : request;
    }
}
