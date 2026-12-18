using MyLibrary.Data;
using MyLibrary.Search;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    readonly HashSet<long> duplicateViews=[];
    const string ViewPrefix=LibraryScope.ViewPrefix;
    static string ViewKey(long id,string dir="")=>LibraryScope.ViewKey(id,dir);
    static string BranchKey(string root,string dir)=>LibraryScope.BranchKey(root,dir);
    static string RebaseTreeKey(string key,string source,string dest)=>LibraryScope.Rebase(key,source,dest);
    static (long? Id,string Dir) Scope(string key)=>LibraryScope.Parse(key);

    Library.SearchQuery CurrentQuery(IReadOnlyCollection<string>? paths=null,bool showMissing=false)=>
        LibraryScope.Query(state.Folder,state.Text,state.Recursive,state.Rules,playlistIds,duplicateViews,paths,showMissing,HiddenRoots);

    void AddMusicTree(NavNode parent,IEnumerable<string> dirs,List<string> roots,
        Dictionary<string,NavNode> map, long? view=null)
    {
        var branches=roots.ToDictionary(r=>r,_=>new HashSet<string>(StringComparer.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase);
        var owners=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string dir in dirs){
            var matching=roots.Where(r=>Library.UnderRoot(dir,r)).OrderByDescending(r=>r.Length);
            foreach(string root in matching){
                for(string? p=dir;p!=null;p=Path.GetDirectoryName(p)){
                    if(!branches[root].Add(p))break;
                    if(!owners.TryGetValue(p,out var owner) || owner.Length<root.Length)owners[p]=root;
                    if(StringComparer.OrdinalIgnoreCase.Equals(p,root))break;
                }
                // Saved results group a hit under its owning library once.
                if(view.HasValue)break;
            }
        }
        foreach(var (root,dirsInRoot) in branches){
            string Key(string path)=>view.HasValue ? ViewKey(view.Value,path) :
                StringComparer.OrdinalIgnoreCase.Equals(owners[path],root) ? path : BranchKey(root,path);
            foreach(string path in dirsInRoot.OrderBy(p=>p.Length).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase)){
                bool top=StringComparer.OrdinalIgnoreCase.Equals(root,path);
                var owner=top ? parent : map[Key(Path.GetDirectoryName(path)!)];
                var node=owner.Add(Key(path),top ? state.RootNames.GetValueOrDefault(root,root) : Path.GetFileName(path),path);
                map[node.Key]=node;
            }
        }
    }

    void SelectResult(long id)
    {
        pendingRootSelection=null; state.Rules.Clear(); state.Text=""; ChangedRules();
        state.Folder=ViewKey(id); BuildTree();
        RevealSelected(true); ReloadFolderView();
    }

    int pendingResults;

    async void SaveResult(Func<long> save)
    {
        pendingResults++;
        CommandsChanged?.Invoke();
        try {
            long id=await Task.Run(save);
            if(!closing)SelectResult(id);
        } catch(Exception ex){if(!closing)ShowMessage(UiLabels.Diagnostic(ex.Message),UiText.Current["SaveSearch"],icon:System.Windows.MessageBoxImage.None);}
        finally {
            pendingResults--;
            if(!closing) CommandsChanged?.Invoke();
        }
    }

    string[] HiddenRoots=>state.HiddenLibraries.Where(key=>Scope(key).Id==null).ToArray();

    sealed record ToolSource(string Label,string Key,string? Root,string[]? Hidden=null)
    {
        public override string ToString()=>Label;
        public Library.SearchQuery? Query(){
            if(Key.Length==0)return Hidden is {Length:>0}?Library.BuildQuery("",true,[],hiddenRoots:Hidden):null;
            var (id,dir)=Scope(Key);
            return Library.BuildQuery(dir,true,[],viewId:id is >0?id:null,root:Root,collection:id is <0?-id:null);
        }
    }

    List<ToolSource> Sources()
    {
        List<ToolSource> sources=[new(UiText.Current["AllLibraries"],"",null,HiddenRoots)];
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var node in AllNodes()){
            if(node.Key.Length==0)continue;
            var (id,dir)=Scope(node.Key);
            string? libraryRoot=id==null && node.Parent==root?dir:null;
            if(libraryRoot!=null)seen.Add(libraryRoot);
            sources.Add(new(node.Path,node.Key,libraryRoot));
        }
        sources.AddRange(db.Paths("roots").Where(r=>!seen.Contains(r) && !IsHidden(r)).Select(root=>new ToolSource(root,root,root)));
        return sources;
    }

    static ToolSource InitialSource(List<ToolSource> sources,string key)=>sources.FirstOrDefault(s=>s.Key==key)??sources[0];

    IReadOnlyList<MenuEntry> SourceEntries(string key)=>[
        Entry(UiText.Current["FindDuplicates"],Ui.SymbolRegular.DocumentCopy24,()=>OpenDuplicateWizardFor(key)),
        Entry(UiText.Current["GenreCleanup"],Ui.SymbolRegular.Broom24,()=>OpenGenreCleanupFor(key))];

    IReadOnlyList<MenuEntry> SavedMenu(NavNode node,long id)
    {
        string name=node.Text;
        List<MenuEntry> entries=[];
        if(duplicateViews.Contains(id))entries.Add(Entry(UiText.Current["OpenDuplicates"],Ui.SymbolRegular.DocumentCopy24,()=>ReviewDuplicateGroup(id,0)));
        entries.AddRange([..SourceEntries(ViewKey(id)),
            Entry(UiText.Current["RenameLibrary"],Ui.SymbolRegular.Rename24,()=>RenameSavedFolder(id,name)),
            ExportMenu(id,name,true),Separator,
            Entry(UiText.Current["RemoveLibrary"],Ui.SymbolRegular.Delete24,()=>{
                if(node.Children.Count>0 && !Confirm(UiText.Format("ConfirmRemoveLibrary",name),UiText.Current["RemoveLibraryTextText"]))return;
                db.RemoveView(id);BuildTree();ReloadFolderView();
            })]);
        return entries;
    }

    void OpenDuplicateWizard()=>OpenDuplicateWizardFor("");
    void OpenDuplicateWizardFor(string initialKey)
    {
        var sources=Sources();
        var fields=Library.FileCriteria.Keys.Concat(Engine.Fields.Keys.Where(f=>f!="Alla vanliga" && f!="Filnamn"));
        if(Dialogs.DuplicateWizard.Ask(OwnerHandle,state.Dark,sources,InitialSource(sources,initialKey),fields,
            set=>Library.CanFindDuplicates(set)) is not var (source,chosen))return;
        var query=((ToolSource)source).Query();
        SaveResult(()=>db.SaveDuplicates(chosen,source:query));
    }

    void RenameSavedFolder(long id,string name)
    {
        RenameTreeLabel(UiText.Current["RenameLibraryText"],name,value=>db.RenameView(id,value));
    }

    void RenameRootLabel(string path)
    {
        RenameTreeLabel(UiText.Current["RenameLibraryFolderText"],state.RootNames.GetValueOrDefault(path,path),value=>{
            if(value==path) state.RootNames.Remove(path);
            else state.RootNames[path]=value;
            state.Save(settingsPath);
        });
    }

    void RenameTreeLabel(string title,string name,Action<string> save)
    {
        if(Dialogs.TextPrompt.Ask(OwnerHandle,state.Dark,title,name,UiText.Current["Save"],name.Length)?.Trim() is {Length:>0} value){save(value);BuildTree();}
    }
}
