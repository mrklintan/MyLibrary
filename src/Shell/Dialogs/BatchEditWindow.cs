using MyLibrary.Data;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using SW=System.Windows;
using C=System.Windows.Controls;
using Ui=Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

internal sealed partial class BatchEditWindow : Ui.FluentWindow
{
    readonly bool dark;
    readonly C.DockPanel body=new();
    readonly C.TextBlock status=new(){TextWrapping=SW.TextWrapping.Wrap,Margin=new(0,8,0,0)};
    readonly Ui.Button write=DialogFrame.Primary(UiText.Current["WriteTags"]);
    readonly CancellationTokenSource stop=new();
    BatchSelection selection=new([],[]);
    internal int LoadedFiles=>selection.Files.Count;

    internal BatchEditWindow(MyLibrary.App.Settings state,string settingsPath,string[] paths)
    {
        dark=state.Dark;
        Title=UiText.Current["BatchTitle"];
        Width=850;Height=690;MinWidth=620;MinHeight=420;
        if(!state.BatchBounds.IsEmpty)WindowLayout.Restore(this,state.BatchBounds,null,state.BatchMaximized);
        write.IsEnabled=false;write.IsDefault=false;
        void Accept(){if(write.IsEnabled && plan.Valid && plan.Changed>0)DialogResult=true;}
        write.Click+=(_,_)=>Accept();
        PreviewKeyDown+=(_,e)=>{
            if(System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control && e.Key==System.Windows.Input.Key.Enter){
                e.Handled=true;
                Accept();
            }
        };
        C.DockPanel.SetDock(status,C.Dock.Bottom);
        body.Children.Add(status);
        DialogFrame.Compose(this,body,true,write,DialogFrame.Secondary(UiText.Current["Cancel"],true)).ShowMinimize=true;
        status.Text=UiText.Format("BatchLoading",0,paths.Length);
        ContentRendered+=async (_,_)=>{
            try{
                var progress=new Progress<BatchProgress>(p=>status.Text=UiText.Format("BatchLoading",p.Completed,p.Total));
                selection=await BatchTags.ReadAsync(paths,stop.Token,progress);
                if(!stop.IsCancellationRequested)ShowFields();
            }
            catch(OperationCanceledException) when(stop.IsCancellationRequested){}
            catch(Exception e){status.Text=UiLabels.Diagnostic(e.Message);}
        };
        Closing+=(_,_)=>{
            stop.Cancel();
            state.BatchMaximized=WindowState==SW.WindowState.Maximized;
            state.BatchBounds=WindowLayout.Capture(this);
            state.Save(settingsPath);
        };
    }

    internal static (BatchTagPlan Plan,BatchFile[] Skipped)? Run(nint owner,MyLibrary.App.Settings state,string settingsPath,string[] paths)
    {
        var dialog=new BatchEditWindow(state,settingsPath,paths);
        return WindowTheme.ShowDialog(dialog,owner,state.Dark,!state.BatchBounds.IsEmpty)==true
            ?(dialog.plan,dialog.selection.Files.Where(f=>f.Skip!=BatchSkip.None).ToArray()):null;
    }
}
