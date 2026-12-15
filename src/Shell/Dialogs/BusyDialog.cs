using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Modal indeterminate progress for one background job. It cannot be closed until the job has finished.
internal sealed class BusyDialog : Ui.FluentWindow
{
    bool finished;
    Exception? failure;

    BusyDialog(string title,Func<IProgress<string>,Task> work)
    {
        Title=title;
        Width=440;MinHeight=0;SizeToContent=SW.SizeToContent.Height;ResizeMode=SW.ResizeMode.NoResize;
        var bar=new Controls.ProgressBar{Height=4,IsIndeterminate=true};
        SW.Automation.AutomationProperties.SetName(bar,title);
        var text=new Controls.TextBlock{Margin=new SW.Thickness(0,8,0,0),Visibility=SW.Visibility.Collapsed};
        SW.Automation.AutomationProperties.SetLiveSetting(text,SW.Automation.AutomationLiveSetting.Polite);
        var body=new Controls.StackPanel();
        body.Children.Add(bar);body.Children.Add(text);
        DialogFrame.Compose(this,body,false);
        Closing+=(_,e)=>e.Cancel=!finished;
        var progress=new Progress<string>(value=>{text.Text=value;text.Visibility=SW.Visibility.Visible;});
        ContentRendered+=async (_,_)=>{
            try{await work(progress);}
            catch(Exception ex){failure=ex;}
            finally{finished=true;Close();}
        };
    }

    // A failure in the job is rethrown to the caller after the dialog has closed.
    internal static void Run(nint owner,bool dark,string title,Func<Task> work)=>Run(owner,dark,title,_=>work());

    /// <summary>The job can report a line of text, for example "Döper om 37 av 100…", shown under the bar.</summary>
    internal static void Run(nint owner,bool dark,string title,Func<IProgress<string>,Task> work)
    {
        var dialog=new BusyDialog(title,work);
        WindowTheme.ShowDialog(dialog,owner,dark);
        if(dialog.failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(dialog.failure).Throw();
    }
}
