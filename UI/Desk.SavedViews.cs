using MyLibrary.Data;
using MyLibrary.Search;

namespace MyLibrary.UI;

public partial class Desk
{
    readonly HashSet<long> duplicateViews=[];
    readonly ContextMenuStrip savedMenu=new();
    const string ViewPrefix="view:";
    static string ViewKey(long id,string dir="")=>$"{ViewPrefix}{id}|{dir}";
    const string BranchPrefix="branch:";
    static string BranchKey(string root,string dir)=>$"{BranchPrefix}{root}|{dir}";
    static string RebaseTreeKey(string key,string source,string dest)
    {
        if(key.StartsWith(BranchPrefix,StringComparison.Ordinal)){
            var pair=key[BranchPrefix.Length..].Split('|',2);
            return BranchKey(Library.Rebase(pair[0],source,dest),Library.Rebase(pair[1],source,dest));
        }
        var scope=Scope(key);
        return scope.Id is long id ? ViewKey(id,Library.Rebase(scope.Dir,source,dest)) : Library.Rebase(key,source,dest);
    }
    static (long? Id,string Dir) Scope(string key)
    {
        if(key.StartsWith(BranchPrefix,StringComparison.Ordinal))return (null,key[(key.IndexOf('|')+1)..]);
        if(!key.StartsWith(ViewPrefix,StringComparison.Ordinal)) return (null,key);
        var parts=key[ViewPrefix.Length..].Split('|',2);
        return parts.Length==2 && long.TryParse(parts[0],out var id)?(id,parts[1]):(null,"");
    }

    Library.SearchQuery CurrentQuery(IReadOnlyCollection<string>? paths=null,bool showMissing=false)
    {
        var scope=Scope(state.Folder);
        var rules=state.Rules.ToList();
        if(!string.IsNullOrWhiteSpace(query.Text))rules.Add(new("Alla vanliga","Innehåller",query.Text,"OCH"));
        return Library.BuildQuery(scope.Dir,recursive.Checked,rules,paths,scope.Id is >0 ? scope.Id : null,scope.Id.HasValue && duplicateViews.Contains(scope.Id.Value),media:true,collection:scope.Id is <0 ? -scope.Id : null,showMissing:showMissing);
    }

    void AddMusicTree(TreeNode parent,IEnumerable<string> dirs,List<string> roots,
        Dictionary<string,TreeNode> map, long? view=null)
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
                var node=owner.Nodes.Add(top ? state.RootNames.GetValueOrDefault(root,root) : Path.GetFileName(path));
                node.ToolTipText=path;node.Tag=Key(path);map[(string)node.Tag]=node;
            }
        }
    }

    void SelectResult(long id)
    {
        pendingRootSelection=null; state.Rules.Clear(); query.Clear(); ChangedRules();
        state.Folder=ViewKey(id); BuildTree();
        tree.SelectedNode?.Expand(); ReloadFolderView();
    }

    int pendingResults;
    readonly Label savingResult = new() { Text="Sparar sökresultat …", AutoSize=true, Dock=DockStyle.Right, Visible=false };

    async void SaveResult(Func<long> save)
    {
        pendingResults++;
        savingResult.Visible=true;
        try {
            long id=await Task.Run(save);
            if(!closing)SelectResult(id);
        } catch(Exception ex){if(!closing)MessageBox.Show(this,ex.Message,"Spara sökning");}
        finally {
            pendingResults--;
            if(!closing) savingResult.Visible=pendingResults>0;
        }
    }

    sealed record ToolSource(string Label,string Key,string? Root)
    {
        public override string ToString()=>Label;
        public Library.SearchQuery? Query(){
            if(Key.Length==0)return null;
            var (id,dir)=Scope(Key);
            return Library.BuildQuery(dir,true,[],viewId:id is >0?id:null,root:Root,collection:id is <0?-id:null);
        }
    }

    ComboBox SourcePicker(string initialKey){
        var picker=new ThemedComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Sök i bibliotek"};
        picker.Items.Add(new ToolSource("Alla bibliotek","",null));
        var roots=db.Paths("roots");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var node in Nodes(tree.Nodes)){
            if(node.Tag is not string key || key.Length==0)continue;
            var (id,dir)=Scope(key);
            string? root=id==null && node.Parent==tree.Nodes[0]?dir:null;
            if(root!=null)seen.Add(root);
            string label=node.FullPath[(tree.Nodes[0].FullPath.Length+tree.PathSeparator.Length)..];
            picker.Items.Add(new ToolSource(label,key,root));
        }
        foreach(var root in roots.Where(r=>!seen.Contains(r)))picker.Items.Add(new ToolSource(root,root,root));
        picker.SelectedItem=picker.Items.Cast<ToolSource>().FirstOrDefault(s=>s.Key==initialKey)??picker.Items[0];
        return picker;
    }

    void AddSourceCommands(ContextMenuStrip menu,Func<string> key){
        AddCommand(menu,"Sök dubletter…","\uE8A5",()=>OpenDuplicateWizardFor(key()));
        AddCommand(menu,"Genre Cleanup…","\uE8D2",()=>OpenGenreCleanupFor(key()));
    }

    void OpenDuplicateWizard()=>OpenDuplicateWizardFor("");
    void OpenDuplicateWizardFor(string initialKey)
    {
        using var form=new Form {Text="Sök dubletter…",Font=Font,ClientSize=new Size(580,460),
            MinimumSize=new Size(440,370),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new(12),ColumnCount=1,RowCount=5};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var style in new[]{SizeType.AutoSize,SizeType.AutoSize,SizeType.Percent,SizeType.AutoSize,SizeType.AutoSize})
            layout.RowStyles.Add(new(style,style==SizeType.Percent?100:0));
        var heading=new Label{Text="1. Välj källa och fält att jämföra",AutoSize=true};
        var scope=SourcePicker(initialKey);scope.Dock=DockStyle.Top;
        var page=new Panel{Dock=DockStyle.Fill};
        var fields=new CheckedListBox{CheckOnClick=true,Dock=DockStyle.Fill,IntegralHeight=false};
        fields.Items.AddRange(Library.FileCriteria.Keys.Concat(Engine.Fields.Keys.Where(f=>f!="Alla vanliga" && f!="Filnamn")).Cast<object>().ToArray());
        var hint=new Label{Text="Välj minst ett filfält eller två ID3-fält.",AutoSize=true};
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        Button Action(string text)=>new(){Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new(7,2,7,2)};
        var back=Action("Tillbaka");back.Enabled=false;
        var next=Action("Nästa");next.Enabled=false;
        var cancel=Action("Avbryt");cancel.DialogResult=DialogResult.Cancel;
        var summary=new Label{Dock=DockStyle.Fill,Visible=false,AutoEllipsis=true};
        page.Controls.AddRange([summary,fields]);buttons.Controls.AddRange([cancel,next,back]);
        layout.Controls.Add(heading,0,0);layout.Controls.Add(scope,0,1);layout.Controls.Add(page,0,2);
        layout.Controls.Add(hint,0,3);layout.Controls.Add(buttons,0,4);form.Controls.Add(layout);
        string[] Selected()=>fields.CheckedItems.Cast<string>().ToArray();
        fields.ItemCheck+=(_,e)=>{
            var choices=Selected().ToHashSet();
            string field=(string)fields.Items[e.Index];
            if(e.NewValue==CheckState.Checked)choices.Add(field);else choices.Remove(field);
            next.Enabled=Library.CanFindDuplicates(choices);
        };
        next.Click+=(_,_)=>{
            if(!fields.Visible){form.DialogResult=DialogResult.OK;return;}
            fields.Visible=false; summary.Visible=true;back.Enabled=true;next.Text="Sök";
            heading.Text="2. Granska sökningen"; scope.Enabled=false;
            summary.Text=string.Join(", ",Selected())+Environment.NewLine+Environment.NewLine+
                "Filer där alla valda fält matchar hamnar i samma dublettgrupp.";
            hint.Text="Träffarna sparas i en virtuell mapp.";
        };
        back.Click+=(_,_)=>{summary.Visible=false;fields.Visible=true;back.Enabled=false;next.Text="Nästa";
            heading.Text="1. Välj källa och fält att jämföra";scope.Enabled=true;hint.Text="Välj minst ett filfält eller två ID3-fält.";};
        form.AcceptButton=next;form.CancelButton=cancel;
        if(ShowThemedDialog(form,this)==DialogResult.OK){var selected=Selected();var source=((ToolSource)scope.SelectedItem!).Query();SaveResult(()=>db.SaveDuplicates(selected,source:source));}
    }

    void RenameSavedFolder(long id,string name)
    {
        RenameTreeLabel("Döp om bibliotek",name,value=>db.RenameView(id,value));
    }

    void RenameRootLabel(string path)
    {
        RenameTreeLabel("Döp om biblioteksmapp",state.RootNames.GetValueOrDefault(path,path),value=>{
            if(value==path) state.RootNames.Remove(path);
            else state.RootNames[path]=value;
            state.Save(settingsPath);
        });
    }

    void RenameTreeLabel(string title,string name,Action<string> save)
    {
        using var form=new Form{Text=title,ClientSize=new Size(380,100),Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
        var input=new TextBox{Text=name,Left=10,Top=10,Width=360};
        var ok=new Button{Text="Spara",DialogResult=DialogResult.OK,Left=170,Top=54,Width=94};
        var cancel=new Button{Text="Avbryt",DialogResult=DialogResult.Cancel,Left=276,Top=54,Width=94};
        form.Controls.AddRange([input,ok,cancel]);form.AcceptButton=ok;form.CancelButton=cancel;input.SelectAll();
        if(ShowThemedDialog(form,this)==DialogResult.OK && input.Text.Trim() is { Length: > 0 } value){ save(value); BuildTree(); }
    }
}
