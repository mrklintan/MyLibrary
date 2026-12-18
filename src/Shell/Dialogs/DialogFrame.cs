using SW = System.Windows;
using Controls = System.Windows.Controls;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Dialogs;

// Shared Fluent dialog layout: title bar, padded body and a right-aligned button row.
internal static class DialogFrame
{
    internal static Ui.TitleBar Compose(Ui.FluentWindow window,SW.UIElement body,bool closable,params Ui.Button[] buttons)
    {
        var layout=new Controls.DockPanel();
        var titleBar=new Ui.TitleBar{Title=window.Title,ShowMinimize=false,ShowMaximize=true,ShowClose=closable};
        Controls.DockPanel.SetDock(titleBar,Controls.Dock.Top);
        layout.Children.Add(titleBar);
        if(buttons.Length>0){
            var row=new Controls.StackPanel{Orientation=Controls.Orientation.Horizontal,HorizontalAlignment=SW.HorizontalAlignment.Right,
                Margin=new SW.Thickness(24,0,24,24)};
            for(int i=0;i<buttons.Length;i++){
                if(i>0)buttons[i].Margin=new SW.Thickness(8,0,0,0);
                row.Children.Add(buttons[i]);
            }
            Controls.DockPanel.SetDock(row,Controls.Dock.Bottom);
            layout.Children.Add(row);
        }
        if(body is SW.FrameworkElement element)element.Margin=new SW.Thickness(24,16,24,24);
        layout.Children.Add(body);
        window.Content=layout;
        // Measure the initial height once. SizeToContent would also shrink a maximized window.
        if(window.SizeToContent==SW.SizeToContent.Height){
            window.Loaded+=(_,_)=>{
                window.Height=window.ActualHeight;
                window.SizeToContent=SW.SizeToContent.Manual;
            };
        }
        return titleBar;
    }

    internal static Ui.Button Primary(string text)
    {
        var button=Labelled(text);
        SetPrimary(button,true);
        return button;
    }

    internal static void SetPrimary(Ui.Button button,bool primary)
    {
        button.IsDefault=primary;
        button.Appearance=primary?Ui.ControlAppearance.Primary:Ui.ControlAppearance.Secondary;
    }

    internal static Ui.Button Secondary(string text,bool cancel=false)
    {
        var button=Labelled(text);
        button.IsCancel=cancel;
        return button;
    }

    // The accent Stäng of windows that apply changes at once; it also closes a window shown without ShowDialog, where IsCancel does not.
    internal static Ui.Button CloseButton(SW.Window window)
    {
        var close=Primary(UiText.Current["Close"]);
        close.IsCancel=true;
        close.Click+=(_,_)=>window.Close();
        return close;
    }

    // An empty style keeps the app-wide TextBlock style off the label, so it inherits the foreground that the WPF-UI
    // button template sets for its normal, accent and disabled states.
    static readonly SW.Style PlainLabel=new(typeof(Controls.TextBlock));

    // A removable chip, as for the genres in Skapa DJ set and the fields in Kopiera till mapp.
    internal static Ui.Button Chip(string text,string automationName,Action remove)
    {
        var chip=Secondary(text+" ×");
        chip.MinWidth=0;chip.Margin=new SW.Thickness(8,0,0,0);
        SW.Automation.AutomationProperties.SetName(chip,automationName);
        chip.Click+=(_,_)=>remove();
        return chip;
    }

    static Ui.Button Labelled(string text)
    {
        var button=new Ui.Button{Content=new Controls.TextBlock{Text=text,Style=PlainLabel},MinWidth=96};
        SW.Automation.AutomationProperties.SetName(button,text);
        return button;
    }

    internal static void Relabel(Ui.Button button,string text)
    {
        ((Controls.TextBlock)button.Content).Text=text;
        SW.Automation.AutomationProperties.SetName(button,text);
    }

    internal static void OnToggle(Controls.CheckBox check,Action changed){check.Checked+=(_,_)=>changed();check.Unchecked+=(_,_)=>changed();}

    internal static Controls.TextBlock Caption(string text)=>new(){Text=text,Margin=new SW.Thickness(0,12,0,4)};

    // A wrapping error line in the theme's critical colour that screen readers announce when it changes.
    internal static Controls.TextBlock ErrorLine()
    {
        var line=new Controls.TextBlock{TextWrapping=SW.TextWrapping.Wrap,Margin=new SW.Thickness(0,4,0,0)};
        line.SetResourceReference(Controls.TextBlock.ForegroundProperty,"SystemFillColorCriticalBrush");
        SW.Automation.AutomationProperties.SetLiveSetting(line,SW.Automation.AutomationLiveSetting.Polite);
        return line;
    }
    internal static Controls.TextBlock ErrorLine(string path)
    {
        var line=ErrorLine();
        line.SetBinding(Controls.TextBlock.TextProperty,new SW.Data.Binding(path));
        return line;
    }

    // WPF-UI list with a muted selection fill and accent pill, padded rows and the app's theme-aware focus ring.
    internal static Ui.ListView List(Controls.SelectionMode mode=Controls.SelectionMode.Single)=>new(){SelectionMode=mode,
        ItemContainerStyle=new SW.Style(typeof(Ui.ListViewItem),(SW.Style?)SW.Application.Current?.TryFindResource(typeof(Ui.ListViewItem))){Setters={
            new SW.Setter(Controls.Control.PaddingProperty,new SW.Thickness(10,6,8,6)),
            // The focus ring reaches 3 px outside the item; the margin keeps the list's viewport from clipping it.
            new SW.Setter(SW.FrameworkElement.MarginProperty,new SW.Thickness(3)),
            new SW.Setter(SW.FrameworkElement.FocusVisualStyleProperty,new SW.DynamicResourceExtension("DefaultControlFocusVisualStyle"))}}};
}
