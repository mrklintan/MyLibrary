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
    const string Waiting="Förhandsgranska för att se vilka filer som ändras.";
    readonly Controls.ComboBox fields=new(){MinWidth=160};
    readonly Controls.ComboBox mode=new(){MinWidth=180,Margin=new SW.Thickness(8,0,0,0)};
    readonly Controls.CheckBox regex=new(){Content="Regex",Margin=new SW.Thickness(12,0,0,0),VerticalAlignment=SW.VerticalAlignment.Center};
    readonly Ui.TextBox input=new(){PlaceholderText="Söktext eller reguljärt uttryck",Margin=new SW.Thickness(0,12,0,0)};
    readonly Controls.TextBlock count=new(){Text=Waiting,Margin=new SW.Thickness(0,12,0,8)};
    readonly Ui.ListView preview=DialogFrame.List();
    readonly Ui.Button find=DialogFrame.Primary("Förhandsgranska");
    readonly Ui.Button apply=DialogFrame.Primary("Verkställ");
    readonly CancellationTokenSource stopped=new();
    List<string> matches=[];

    internal string Field=>(string)fields.SelectedItem;
    internal bool Regex=>regex.IsChecked==true;
    bool Adding=>mode.SelectedIndex==0;
    bool Quality=>Field is DuplicateQuality.Lower or DuplicateQuality.Better;

    MarkSearchDialog(DataTable rows,DuplicateMarks marks,bool add,string initialField,bool initialRegex)
    {
        Title="Sök och markera dubletter";
        Width=700;Height=430;MinWidth=530;MinHeight=350;
        fields.ItemsSource=Engine.Fields.Keys.Concat(["Sökväg",DuplicateQuality.Lower,DuplicateQuality.Better]).ToArray();
        fields.SelectedItem=((string[])fields.ItemsSource).Contains(initialField)?initialField:((string[])fields.ItemsSource)[0];
        mode.ItemsSource=new[]{"Lägg till markering","Ta bort markering"};mode.SelectedIndex=add?0:1;
        regex.IsChecked=initialRegex;
        SW.Automation.AutomationProperties.SetName(fields,"Fält");SW.Automation.AutomationProperties.SetName(mode,"Markering");
        SW.Automation.AutomationProperties.SetName(input,"Söktext");
        SW.Automation.AutomationProperties.SetLiveSetting(count,SW.Automation.AutomationLiveSetting.Polite);
        var options=new Controls.WrapPanel();
        options.Children.Add(fields);options.Children.Add(mode);options.Children.Add(regex);
        apply.IsEnabled=false;Accept(find);
        var cancel=DialogFrame.Secondary("Avbryt",true);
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
                if(quality){options.IsEnabled=find.IsEnabled=false;count.Text="Jämför filer i varje grupp…";}
                string selected=Field,pattern=input.Text;bool useRegex=Regex;
                var paths=quality?await Task.Run(()=>DuplicateQuality.Find(rows,better,token)):DuplicateMarks.Find(rows,selected,pattern,useRegex);
                if(token.IsCancellationRequested)return;
                matches=paths.Where(p=>marks.Contains(p)!=Adding).ToList();
                preview.ItemsSource=matches;count.Text=$"{matches.Count} markeringar ändras.";
                apply.IsEnabled=matches.Count>0;
                if(apply.IsEnabled){Accept(apply);FocusOn(apply);}
            }catch(ArgumentException ex){count.Text=ex.Message;}
             catch(RegexMatchTimeoutException){count.Text="Uttrycket tog för lång tid. Begränsa sökningen.";}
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
