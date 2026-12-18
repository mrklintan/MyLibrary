using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Two-step wizard: choose a source and fields, then review the duplicate search before it runs.
internal sealed class DuplicateWizard : Ui.FluentWindow
{
    static string FirstHeading=>UiText.Current["Text1ChooseSourceAndFieldsToCompare"];
    static string FirstHint=>UiText.Current["ChooseAtLeastOneFileFieldOrTwoID3Fields"];
    readonly Controls.ComboBox source=new(){Margin=new SW.Thickness(0,8,0,0)};
    readonly List<Controls.CheckBox> fields=[];

    internal string[] Selected=>fields.Where(f=>f.IsChecked==true).Select(f=>(string)f.Tag).ToArray();
    internal object Source=>source.SelectedItem;

    DuplicateWizard(IReadOnlyList<object> sources,object selected,IEnumerable<string> choices,Func<IReadOnlySet<string>,bool> valid)
    {
        Title=UiText.Current["FindDuplicatesText"];
        Width=580;Height=460;MinWidth=440;MinHeight=370;
        var heading=new Controls.TextBlock{Text=FirstHeading,FontWeight=SW.FontWeights.SemiBold};
        source.ItemsSource=sources;source.SelectedItem=selected;
        SW.Automation.AutomationProperties.SetName(source,UiText.Current["SearchInLibrary"]);
        var list=new Controls.StackPanel();
        foreach(string field in choices){
            var check=new Controls.CheckBox{Tag=field,Content=UiLabels.Label(field)};
            fields.Add(check);list.Children.Add(check);
        }
        var page=new Controls.ScrollViewer{Content=list,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Margin=new SW.Thickness(0,8,0,0)};
        var summary=new Controls.TextBlock{TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,8,0,0)};
        var hint=new Controls.TextBlock{Text=FirstHint,Margin=new SW.Thickness(0,8,0,0),TextWrapping=SW.TextWrapping.Wrap};
        hint.SetResourceReference(Controls.TextBlock.ForegroundProperty,"TextFillColorSecondaryBrush");
        var back=DialogFrame.Secondary(UiText.Current["Back"]);back.IsEnabled=false;
        var next=DialogFrame.Primary(UiText.Current["Next"]);next.IsEnabled=false;
        var cancel=DialogFrame.Secondary(UiText.Current["Cancel"],true);
        foreach(var check in fields)DialogFrame.OnToggle(check,()=>next.IsEnabled=valid(Selected.ToHashSet()));
        var body=new Controls.DockPanel();
        foreach(var top in new SW.UIElement[]{heading,source}){Controls.DockPanel.SetDock(top,Controls.Dock.Top);body.Children.Add(top);}
        Controls.DockPanel.SetDock(hint,Controls.Dock.Bottom);body.Children.Add(hint);
        body.Children.Add(page);
        void Step(bool review){
            source.IsEnabled=!review;back.IsEnabled=review;
            heading.Text=review?UiText.Current["Text2ReviewSearch"]:FirstHeading;
            hint.Text=review?UiText.Current["MatchesAreSavedInAVirtualFolder"]:FirstHint;
            DialogFrame.Relabel(next,review?UiText.Current["Find"]:UiText.Current["Next"]);
            summary.Text=string.Join(", ",Selected.Select(UiLabels.Label))+Environment.NewLine+Environment.NewLine+UiText.Current["FilesMatchingAllSelectedFieldsAreGrouped"];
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
