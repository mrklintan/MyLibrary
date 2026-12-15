using MyLibrary.Data;
using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Replaces dead links in a custom library with matching files from a physical library.
internal sealed class LinkRepairDialog : Ui.FluentWindow
{
    readonly ILibrary db;
    readonly long node;
    readonly IReadOnlyList<string> roots;
    readonly Controls.ComboBox missing=new();
    readonly Controls.ComboBox library=new();
    readonly Controls.ComboBox standard=new(){ItemsSource=new[]{"Artist + Titel","Titel + Album","Eget val"}};
    readonly List<Controls.CheckBox> fields=[];
    readonly Controls.StackPanel matches=new();
    readonly Controls.TextBlock hint=new(){Margin=new SW.Thickness(0,8,0,8),TextWrapping=SW.TextWrapping.Wrap};
    readonly Ui.Button preview=DialogFrame.Primary("Förhandsgranska");
    readonly Ui.Button apply=DialogFrame.Secondary("Reparera markerade");
    int revision;
    bool preset;

    internal string[] Fields=>fields.Where(f=>f.IsChecked==true).Select(f=>(string)f.Content).ToArray();
    internal string? Root=>library.SelectedIndex>=0?roots[library.SelectedIndex]:null;
    string[] Checked=>matches.Children.OfType<Controls.CheckBox>().Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToArray();

    LinkRepairDialog(ILibrary db,long node,string? initialPath,App.Settings state)
    {
        this.db=db;this.node=node;
        roots=db.Paths("roots");
        Title="Reparera döda länkar";
        Width=870;Height=600;MinWidth=620;MinHeight=520;
        library.ItemsSource=roots.Select(root=>$"{state.RootNames.GetValueOrDefault(root,Path.GetFileName(root))}  —  {root}").ToArray();
        if(roots.Count>0)library.SelectedIndex=Math.Max(0,roots.ToList().IndexOf(state.RepairRoot));
        var fieldPanel=new Controls.WrapPanel();
        foreach(string field in Library.RepairFields){
            var check=new Controls.CheckBox{Content=field,MinWidth=142,IsChecked=state.RepairFields.Contains(field)};
            DialogFrame.OnToggle(check,()=>{if(!preset)standard.SelectedIndex=2;ClearPreview();});
            fields.Add(check);fieldPanel.Children.Add(check);
        }
        var chosen=state.RepairFields.ToHashSet();
        standard.SelectedIndex=chosen.SetEquals(["Artist","Titel"])?0:chosen.SetEquals(["Titel","Album"])?1:2;
        SW.Automation.AutomationProperties.SetName(missing,"Död länk");
        SW.Automation.AutomationProperties.SetName(library,"Sök i fysiskt bibliotek");
        SW.Automation.AutomationProperties.SetName(standard,"Matcha alla valda fält");
        SW.Automation.AutomationProperties.SetLiveSetting(hint,SW.Automation.AutomationLiveSetting.Polite);
        var top=new Controls.StackPanel();
        foreach(var (caption,control) in new (string,SW.UIElement)[]{("Död länk",missing),("Sök i fysiskt bibliotek",library),("Matcha alla valda fält",standard)}){
            top.Children.Add(DialogFrame.Caption(caption));top.Children.Add(control);
        }
        top.Children.Add(new Controls.ScrollViewer{Content=fieldPanel,MaxHeight=100,Margin=new SW.Thickness(0,8,0,0),
            VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto});
        top.Children.Add(hint);
        var body=new Controls.DockPanel();
        Controls.DockPanel.SetDock(top,Controls.Dock.Top);
        body.Children.Add(top);
        body.Children.Add(new Controls.ScrollViewer{Content=matches,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=Controls.ScrollBarVisibility.Auto});
        apply.IsEnabled=false;
        DialogFrame.Compose(this,body,true,preview,apply,DialogFrame.Secondary("Stäng",true));
        standard.SelectionChanged+=(_,_)=>{
            if(standard.SelectedIndex==2)return;
            preset=true;
            try{foreach(var check in fields)check.IsChecked=(string)check.Content=="Titel" || (string)check.Content==(standard.SelectedIndex==0?"Artist":"Album");}
            finally{preset=false;}
            ClearPreview();
        };
        missing.SelectionChanged+=(_,_)=>ClearPreview();
        library.SelectionChanged+=(_,_)=>ClearPreview();
        preview.Click+=async (_,_)=>await Preview();
        apply.Click+=(_,_)=>{
            if(missing.SelectedItem is not Library.MissingLink link || Root is not {} root)return;
            try{db.RepairLink(link,root,Fields,Checked);LoadLinks();}
            catch(Exception ex){ClearPreview();hint.Text=ex.Message;}
        };
        LoadLinks();
        if(initialPath!=null && ((IEnumerable<Library.MissingLink>)missing.ItemsSource).FirstOrDefault(l=>StringComparer.OrdinalIgnoreCase.Equals(l.Path,initialPath)) is {} item)
            missing.SelectedItem=item;
    }

    void ClearPreview()
    {
        revision++;matches.Children.Clear();apply.IsEnabled=false;
        preview.IsEnabled=missing.SelectedItem!=null && library.SelectedIndex>=0;
        hint.Text=missing.SelectedItem==null?"Inga döda länkar i mappen eller dess undermappar.":"Förhandsgranska för att hitta ersättningsfiler.";
    }

    void LoadLinks()
    {
        var links=db.MissingLinks(node);
        missing.ItemsSource=links;
        missing.IsEnabled=links.Count>0;
        if(links.Count>0)missing.SelectedIndex=0;
        ClearPreview();
    }

    async Task Preview()
    {
        if(missing.SelectedItem is not Library.MissingLink link || Root is not {} root)return;
        ClearPreview();int version=revision;var selected=Fields;
        try{
            hint.Text="Söker…";
            var found=await Task.Run(()=>db.RepairCandidates(link,root,selected));
            if(!IsVisible || version!=revision)return;
            foreach(string path in found){
                var check=new Controls.CheckBox{Content=path,IsChecked=found.Count==1};
                DialogFrame.OnToggle(check,()=>apply.IsEnabled=Checked.Length>0);
                matches.Children.Add(check);
            }
            apply.IsEnabled=Checked.Length>0;
            if(found.Count>0)matches.Children[0].Focus();
            hint.Text=found.Count==0?"Inga träffar. Prova andra fält eller ett annat bibliotek.":$"{found.Count} träffar. Markera ersättningsfiler med mellanslag.";
        }catch(Exception ex){if(IsVisible && version==revision)hint.Text=ex.Message;}
    }

    internal static (string[] Fields,string? Root) Run(nint owner,bool dark,ILibrary db,long node,string? initialPath,App.Settings state)
    {
        var dialog=new LinkRepairDialog(db,node,initialPath,state);
        WindowTheme.ShowDialog(dialog,owner,dark);
        return (dialog.Fields,dialog.Root);
    }
}
