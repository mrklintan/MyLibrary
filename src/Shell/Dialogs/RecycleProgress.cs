using MyLibrary.Shell.Theme;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Modal progress while files move to the Recycle Bin. It cannot be closed until the worker has finished.
internal sealed class RecycleProgress : Ui.FluentWindow
{
    readonly string[] paths;
    readonly Action<int,nint> move;
    readonly Controls.TextBlock current=new(){TextTrimming=SW.TextTrimming.CharacterEllipsis};
    readonly Controls.TextBlock count=new(){Margin=new SW.Thickness(0,8,0,0)};
    readonly Controls.ProgressBar bar=new(){Height=4,Margin=new SW.Thickness(0,12,0,0)};
    bool finished;
    public int Completed {get;private set;}
    public Exception? Error {get;private set;}

    public RecycleProgress(string[] paths,Action<int,nint> move)
    {
        this.paths=paths;
        this.move=move;
        Title="Flyttar till papperskorgen";
        Width=560;MinHeight=0;SizeToContent=SW.SizeToContent.Height;ResizeMode=SW.ResizeMode.NoResize;
        bar.Maximum=paths.Length;
        SW.Automation.AutomationProperties.SetName(bar,Title);
        SW.Automation.AutomationProperties.SetLiveSetting(count,SW.Automation.AutomationLiveSetting.Polite);
        var body=new Controls.StackPanel();
        body.Children.Add(current);body.Children.Add(bar);body.Children.Add(count);
        DialogFrame.Compose(this,body,false);
        Display(0);
        ContentRendered+=(_,_)=>Start();
        Closing+=(_,e)=>e.Cancel=!finished;
    }

    void Display(int completed)
    {
        Completed=completed;
        bar.Value=completed;
        count.Text=$"{completed:N0} av {paths.Length:N0} filer flyttade";
        if(completed<paths.Length){current.Text=paths[completed];current.ToolTip=paths[completed];}
    }

    void Start()
    {
        nint ownerHandle=new SW.Interop.WindowInteropHelper(this).Handle;
        var worker=new Thread(()=>{
            Exception? failure=null;
            try{
                for(int i=0;i<paths.Length;i++){
                    move(i,ownerHandle);
                    int completed=i+1;
                    Dispatcher.Invoke(()=>Display(completed));
                }
            }catch(Exception ex){failure=ex;}
            Dispatcher.BeginInvoke(()=>{Error=failure;finished=true;Close();});
        }){IsBackground=true,Name="MyLibrary papperskorg"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    internal static RecycleProgress Run(nint owner,bool dark,string[] paths,Action<int,nint> move)
    {
        var progress=new RecycleProgress(paths,move);
        WindowTheme.ShowDialog(progress,owner,dark);
        return progress;
    }
}
