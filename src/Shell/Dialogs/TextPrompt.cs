using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// A Fluent dialog that asks for one line of text, for example a new file or folder name.
internal sealed class TextPrompt : Ui.FluentWindow
{
    readonly Controls.TextBox input;

    TextPrompt(string title,string text,string accept,int selection)
    {
        Title=title;
        Width=480;MinHeight=180;SizeToContent=SW.SizeToContent.Height;
        input=new Ui.TextBox{Text=text,VerticalAlignment=SW.VerticalAlignment.Top};
        SW.Automation.AutomationProperties.SetName(input,title);
        var ok=DialogFrame.Primary(accept);
        ok.Click+=(_,_)=>DialogResult=true;
        DialogFrame.Compose(this,input,true,ok,DialogFrame.Secondary(UiText.Current["Cancel"],true));
        Loaded+=(_,_)=>{input.Focus();input.Select(0,selection);};
    }

    internal static string? Ask(nint owner,bool dark,string title,string text,string accept,int selection)
    {
        var prompt=new TextPrompt(title,text,accept,selection);
        return WindowTheme.ShowDialog(prompt,owner,dark)==true ? prompt.input.Text : null;
    }
}
