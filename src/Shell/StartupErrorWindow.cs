using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell;

internal sealed class StartupErrorWindow : Ui.FluentWindow
{
    public StartupErrorWindow(Exception exception)
    {
        Title=UiText.Current["StartupTitle"];
        Width=640;Height=280;MinWidth=440;MinHeight=220;
        WindowStartupLocation=SW.WindowStartupLocation.CenterScreen;
        var body=new Controls.StackPanel();
        body.Children.Add(new Controls.TextBlock {Text=UiText.Current["StartupMessage"],TextWrapping=SW.TextWrapping.Wrap,FontSize=20,Margin=new SW.Thickness(0,0,0,16)});
        body.Children.Add(new Controls.TextBlock {Text=UiLabels.Diagnostic(exception.Message),TextWrapping=SW.TextWrapping.Wrap});
        var scroll=new Controls.ScrollViewer {Content=body,VerticalScrollBarVisibility=Controls.ScrollBarVisibility.Auto};
        Dialogs.DialogFrame.Compose(this,scroll,true,Dialogs.DialogFrame.CloseButton(this));
        SourceInitialized+=(_,_)=>Wpf.Ui.Appearance.WindowBackgroundManager.ApplyDarkThemeToWindow(this);
    }
}
