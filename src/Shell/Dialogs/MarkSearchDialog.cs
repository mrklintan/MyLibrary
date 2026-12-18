using System.Data;
using System.Text.RegularExpressions;
using MyLibrary.Search;
using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Finds duplicate rows by field text or file quality and previews which marks change before applying them.
internal sealed class MarkSearchDialog : Ui.FluentWindow
{
    static string Waiting=>UiText.Current["PreviewToSeeWhichFilesWillChange"];
    readonly Controls.ComboBox fields=new(){MinWidth=160};
    readonly Controls.ComboBox mode=new(){MinWidth=180,Margin=new SW.Thickness(8,0,0,0)};
    readonly Controls.CheckBox regex=new(){Content="Regex",Margin=new SW.Thickness(12,0,0,0),VerticalAlignment=SW.VerticalAlignment.Center};
    readonly Ui.TextBox input=new(){PlaceholderText=UiText.Current["SearchTermOrRegularExpression"],Margin=new SW.Thickness(0,12,0,0)};
    readonly Controls.TextBlock count=new(){Text=Waiting,Margin=new SW.Thickness(0,12,0,8)};
    readonly Ui.ListView preview=DialogFrame.List();
    readonly Ui.Button find=DialogFrame.Primary(UiText.Current["Preview"]);
    readonly Ui.Button apply=DialogFrame.Primary(UiText.Current["Apply"]);
    readonly CancellationTokenSource stopped=new();
    List<string> matches=[];

    internal string Field=>(string)fields.SelectedItem;
    internal bool Regex=>regex.IsChecked==true;
    bool Adding=>mode.SelectedIndex==0;
    bool Quality=>Field is DuplicateQuality.Lower or DuplicateQuality.Better;

    MarkSearchDialog(DataTable rows,DuplicateMarks marks,bool add,string initialField,bool initialRegex)
    {
        Title=UiText.Current["FindAndMarkDuplicates"];
        Width=700;Height=430;MinWidth=530;MinHeight=350;
        fields.ItemTemplate=UiLabels.Template();
        fields.ItemsSource=Engine.SearchFields.Keys.Where(rows.Columns.Contains).Concat([DuplicateQuality.Lower,DuplicateQuality.Better]).ToArray();
        fields.SelectedItem=((string[])fields.ItemsSource).Contains(initialField)?initialField:((string[])fields.ItemsSource)[0];
        mode.ItemsSource=new[]{UiText.Current["AddMarks"],UiText.Current["RemoveMarks"]};mode.SelectedIndex=add?0:1;
        regex.IsChecked=initialRegex;
        SW.Automation.AutomationProperties.SetName(fields,UiText.Current["Field"]);SW.Automation.AutomationProperties.SetName(mode,UiLabels.Label("Markering"));
        SW.Automation.AutomationProperties.SetName(input,UiText.Current["SearchText"]);
        SW.Automation.AutomationProperties.SetLiveSetting(count,SW.Automation.AutomationLiveSetting.Polite);
        var options=new Controls.WrapPanel();
        options.Children.Add(fields);options.Children.Add(mode);options.Children.Add(regex);
        apply.IsEnabled=false;Accept(find);
        var cancel=DialogFrame.Secondary(UiText.Current["Cancel"],true);
        var body=new Controls.DockPanel();
        foreach(var top in new SW.UIElement[]{options,input,count}){Controls.DockPanel.SetDock(top,Controls.Dock.Top);body.Children.Add(top);}
        body.Children.Add(preview);
        DialogFrame.Compose(this,body,true,find,apply,cancel);
        var token=stopped.Token;
        Closing+=(_,_)=>stopped.Cancel();
        Closed+=(_,_)=>stopped.Dispose();
        void FocusInput()=>FocusOn(input.IsEnabled?input:find);
        Loaded+=(_,_)=>UpdateQuality();
        ContentRendered+=(_,_)=>FocusInput();
        input.TextChanged+=(_,_)=>Invalidate();
        fields.SelectionChanged+=(_,_)=>{UpdateQuality();Invalidate();Dispatcher.BeginInvoke(FocusInput);};
        mode.SelectionChanged+=(_,_)=>Invalidate();
        DialogFrame.OnToggle(regex,Invalidate);
        apply.Click+=(_,_)=>{marks.Apply(matches,Adding);DialogResult=true;};
        find.Click+=async (_,_)=>{
            Invalidate();
            try{
                bool quality=Quality,better=Field==DuplicateQuality.Better;
                if(quality){options.IsEnabled=find.IsEnabled=false;count.Text=UiText.Current["ComparingFilesInEachGroup"];}
                string selected=Field,pattern=input.Text;bool useRegex=Regex;
                var paths=quality?await Task.Run(()=>DuplicateQuality.Find(rows,better,token)):DuplicateMarks.Find(rows,selected,pattern,useRegex);
                if(token.IsCancellationRequested)return;
                matches=paths.Where(p=>marks.Contains(p)!=Adding).ToList();
                preview.ItemsSource=matches;count.Text=UiText.Format("MarkChanges",matches.Count);
                apply.IsEnabled=matches.Count>0;
                if(apply.IsEnabled){Accept(apply);FocusOn(apply);}
            }catch(ArgumentException ex){count.Text=UiLabels.Diagnostic(ex.Message);}
             catch(RegexMatchTimeoutException){count.Text=UiText.Current["ExpressionTimedOutNarrowTheSearch"];}
             catch(OperationCanceledException) when(token.IsCancellationRequested){}
             finally{if(!token.IsCancellationRequested)options.IsEnabled=find.IsEnabled=true;}
        };
    }

    // Logical focus survives until the dialog is activated; Focus alone fails while the window is still inactive.
    void FocusOn(SW.IInputElement target){SW.Input.FocusManager.SetFocusedElement(this,target);target.Focus();}

    void UpdateQuality()=>input.IsEnabled=regex.IsEnabled=!Quality;

    void Invalidate()
    {
        matches=[];preview.ItemsSource=null;apply.IsEnabled=false;count.Text=Waiting;Accept(find);
    }

    // Enter runs the preview until there is something to apply, then it applies.
    void Accept(Ui.Button button)
    {
        DialogFrame.SetPrimary(find,button==find);
        DialogFrame.SetPrimary(apply,button==apply);
    }

    internal static (string Field,bool Regex) Run(nint owner,bool dark,DataTable rows,DuplicateMarks marks,bool add,string field,bool regex)
    {
        var dialog=new MarkSearchDialog(rows,marks,add,field,regex);
        WindowTheme.ShowDialog(dialog,owner,dark);
        return (dialog.Field,dialog.Regex);
    }
}
