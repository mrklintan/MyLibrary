using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

/// <summary>Themed replacement for the system MessageBox: the same buttons, default button and results in the app's Fluent theme.</summary>
internal sealed class MessageDialog : Ui.FluentWindow
{
    internal sealed record Request(nint Owner,bool Dark,string Text,string Caption,SW.MessageBoxButton Buttons,SW.MessageBoxImage Icon,SW.MessageBoxResult Default);

    /// <summary>Shows the dialog; Checks can replace it to answer without a window.</summary>
    internal static Func<Request,SW.MessageBoxResult> Present { get; set; }=ShowThemed;

    internal static SW.MessageBoxResult Show(nint owner,bool dark,string text,string caption,SW.MessageBoxButton buttons=SW.MessageBoxButton.OK,
        SW.MessageBoxImage icon=SW.MessageBoxImage.Warning,SW.MessageBoxResult defaultResult=SW.MessageBoxResult.None)=>
        Present(new(owner,dark,text,caption,buttons,icon,defaultResult));

    internal static SW.MessageBoxResult Show(SW.Window owner,bool dark,string text,string caption,SW.MessageBoxButton buttons=SW.MessageBoxButton.OK,
        SW.MessageBoxImage icon=SW.MessageBoxImage.Warning,SW.MessageBoxResult defaultResult=SW.MessageBoxResult.None)=>
        Show(new SW.Interop.WindowInteropHelper(owner).Handle,dark,text,caption,buttons,icon,defaultResult);

    SW.MessageBoxResult result;

    MessageDialog(Request request)
    {
        Title=request.Caption;
        Width=460;MinHeight=180;MaxHeight=SW.SystemParameters.WorkArea.Height;SizeToContent=SW.SizeToContent.Height;
        var choices=request.Buttons switch {
            SW.MessageBoxButton.OKCancel=>new[]{SW.MessageBoxResult.OK,SW.MessageBoxResult.Cancel},
            SW.MessageBoxButton.YesNo=>[SW.MessageBoxResult.Yes,SW.MessageBoxResult.No],
            SW.MessageBoxButton.YesNoCancel=>[SW.MessageBoxResult.Yes,SW.MessageBoxResult.No,SW.MessageBoxResult.Cancel],
            _=>[SW.MessageBoxResult.OK]
        };
        // Like the system MessageBox, the first button is the default unless another is asked for. Esc and Close give
        // Cancel when it exists, otherwise No or OK, so a YesNo question is never answered Yes by closing it.
        var preferred=choices.Contains(request.Default)?request.Default:choices[0];
        var dismiss=choices.Contains(SW.MessageBoxResult.Cancel)?SW.MessageBoxResult.Cancel:choices[^1];
        result=dismiss;
        var buttons=choices.Select(choice=>{
            var button=DialogFrame.Secondary(Label(choice),choice==dismiss);
            DialogFrame.SetPrimary(button,choice==preferred);
            button.Click+=(_,_)=>{result=choice;DialogResult=true;};
            return button;
        }).ToArray();
        var message=new Controls.TextBlock{Text=request.Text,TextWrapping=SW.TextWrapping.Wrap,VerticalAlignment=SW.VerticalAlignment.Center};
        var body=new Controls.DockPanel();
        if(Symbol(request.Icon) is {} symbol){
            var icon=new Ui.SymbolIcon{Symbol=symbol,FontSize=32,Margin=new SW.Thickness(0,0,16,0),VerticalAlignment=SW.VerticalAlignment.Top};
            body.Children.Add(icon);
        }
        // A long text, such as a list of paths, scrolls so the buttons stay on screen.
        body.Children.Add(new Controls.ScrollViewer{Content=message,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto,Focusable=false});
        DialogFrame.Compose(this,body,true,buttons);
        Loaded+=(_,_)=>{
            MaxHeight=double.PositiveInfinity;
            buttons.First(button=>button.IsDefault).Focus();
        };
    }

    static string Label(SW.MessageBoxResult choice)=>choice switch {
        SW.MessageBoxResult.Yes=>UiText.Current["Yes"],SW.MessageBoxResult.No=>UiText.Current["No"],SW.MessageBoxResult.Cancel=>UiText.Current["Cancel"],_=>"OK"
    };

    static Ui.SymbolRegular? Symbol(SW.MessageBoxImage icon)=>icon switch {
        SW.MessageBoxImage.Warning=>Ui.SymbolRegular.Warning24,
        SW.MessageBoxImage.Error=>Ui.SymbolRegular.ErrorCircle24,
        SW.MessageBoxImage.Question=>Ui.SymbolRegular.QuestionCircle24,
        SW.MessageBoxImage.Information=>Ui.SymbolRegular.Info24,
        _=>null
    };

    static SW.MessageBoxResult ShowThemed(Request request)
    {
        var dialog=new MessageDialog(request);
        WindowTheme.ShowDialog(dialog,request.Owner,request.Dark);
        return dialog.result;
    }
}
