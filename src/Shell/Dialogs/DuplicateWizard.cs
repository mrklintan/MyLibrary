using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Two-step wizard: choose a source and fields, then review the duplicate search before it runs.
internal sealed class DuplicateWizard : Ui.FluentWindow
{
    const string FirstHeading="1. Välj källa och fält att jämföra";
    const string FirstHint="Välj minst ett filfält eller två ID3-fält.";
    readonly Controls.ComboBox source=new(){Margin=new SW.Thickness(0,8,0,0)};
    readonly List<Controls.CheckBox> fields=[];

    internal string[] Selected=>fields.Where(f=>f.IsChecked==true).Select(f=>(string)f.Content).ToArray();
    internal object Source=>source.SelectedItem;

    DuplicateWizard(IReadOnlyList<object> sources,object selected,IEnumerable<string> choices,Func<IReadOnlySet<string>,bool> valid)
    {
        Title="Sök dubletter";
        Width=580;Height=460;MinWidth=440;MinHeight=370;
        var heading=new Controls.TextBlock{Text=FirstHeading,FontWeight=SW.FontWeights.SemiBold};
        source.ItemsSource=sources;source.SelectedItem=selected;
        SW.Automation.AutomationProperties.SetName(source,"Sök i bibliotek");
        var list=new Controls.StackPanel();
        foreach(string field in choices){
            var check=new Controls.CheckBox{Content=field};
            fields.Add(check);list.Children.Add(check);
        }
        var page=new Controls.ScrollViewer{Content=list,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Margin=new SW.Thickness(0,8,0,0)};
        var summary=new Controls.TextBlock{TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,8,0,0)};
        var hint=new Controls.TextBlock{Text=FirstHint,Margin=new SW.Thickness(0,8,0,0),TextWrapping=SW.TextWrapping.Wrap};
        hint.SetResourceReference(Controls.TextBlock.ForegroundProperty,"TextFillColorSecondaryBrush");
        var back=DialogFrame.Secondary("Tillbaka");back.IsEnabled=false;
        var next=DialogFrame.Primary("Nästa");next.IsEnabled=false;
        var cancel=DialogFrame.Secondary("Avbryt",true);
        foreach(var check in fields)DialogFrame.OnToggle(check,()=>next.IsEnabled=valid(Selected.ToHashSet()));
        var body=new Controls.DockPanel();
        foreach(var top in new SW.UIElement[]{heading,source}){Controls.DockPanel.SetDock(top,Controls.Dock.Top);body.Children.Add(top);}
        Controls.DockPanel.SetDock(hint,Controls.Dock.Bottom);body.Children.Add(hint);
        body.Children.Add(page);
        void Step(bool review){
            source.IsEnabled=!review;back.IsEnabled=review;
            heading.Text=review?"2. Granska sökningen":FirstHeading;
            hint.Text=review?"Träffarna sparas i en virtuell mapp.":FirstHint;
            DialogFrame.Relabel(next,review?"Sök":"Nästa");
            summary.Text=string.Join(", ",Selected)+Environment.NewLine+Environment.NewLine+"Filer där alla valda fält matchar hamnar i samma dublettgrupp.";
            page.Content=review?summary:list;
        }
        next.Click+=(_,_)=>{if(back.IsEnabled)DialogResult=true;else Step(true);};
        back.Click+=(_,_)=>Step(false);
        DialogFrame.Compose(this,body,true,back,next,cancel);
    }

    internal static (object Source,string[] Fields)? Ask(nint owner,bool dark,IReadOnlyList<object> sources,object selected,
        IEnumerable<string> choices,Func<IReadOnlySet<string>,bool> valid)
    {
        var wizard=new DuplicateWizard(sources,selected,choices,valid);
        return WindowTheme.ShowDialog(wizard,owner,dark)==true ? (wizard.Source,wizard.Selected) : null;
    }
}
