using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell;

internal sealed class StartupErrorWindow : Ui.FluentWindow
{
    public StartupErrorWindow(Exception exception)
    {
        Title="MyLibrary – kunde inte starta";
        Width=640;Height=280;MinWidth=440;MinHeight=220;
        WindowStartupLocation=SW.WindowStartupLocation.CenterScreen;
        var body=new Controls.StackPanel {Margin=new SW.Thickness(24)};
        body.Children.Add(new Controls.TextBlock {Text="MyLibrary kunde inte starta",FontSize=20,Margin=new SW.Thickness(0,0,0,16)});
        body.Children.Add(new Controls.TextBlock {Text=exception.Message,TextWrapping=SW.TextWrapping.Wrap});
        var close=new Ui.Button {Content="Stäng",Margin=new SW.Thickness(0,24,0,0)};
        close.Click+=(_,_)=>Close();
        body.Children.Add(close);
        Content=body;
        SourceInitialized+=(_,_)=>Wpf.Ui.Appearance.WindowBackgroundManager.ApplyDarkThemeToWindow(this);
    }
}
