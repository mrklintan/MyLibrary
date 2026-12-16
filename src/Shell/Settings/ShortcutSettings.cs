using MyLibrary.App;
using MyLibrary.Shell.Dialogs;
using MyLibrary.Shell.Tracks;
using MyLibrary.Shell.Workspace;
using SW = System.Windows;
using Controls = System.Windows.Controls;
using Input = System.Windows.Input;
using Ui = Wpf.Ui.Controls;

namespace MyLibrary.Shell.Settings;

internal sealed class ShortcutSettings(ISettingsService settings,LibraryWorkspace workspace) : SettingsCategory(settings)
{
    public override string Name=>"Kortkommandon";
    public override Ui.SymbolRegular Icon=>Ui.SymbolRegular.Keyboard24;

    internal override SW.FrameworkElement CreateView()
    {
        var panel=new Controls.StackPanel();
        static Controls.TextBlock Text(string text)=>new(){Text=text,TextWrapping=SW.TextWrapping.Wrap,VerticalAlignment=SW.VerticalAlignment.Center};
        panel.Children.Add(Text("Gäller låtlistan i Musikbibliotek. Klicka på en knapp och tryck önskade tangenter. Backsteg tar bort genvägen. Esc avbryter."));
        var reset=DialogFrame.Secondary("Återställ kortkommandon");
        reset.HorizontalAlignment=SW.HorizontalAlignment.Left;
        reset.Margin=new SW.Thickness(0,8,0,12);
        panel.Children.Add(reset);
        var buttons=new Dictionary<ListShortcut,Ui.Button>();
        var message=Text("");
        message.Margin=new SW.Thickness(0,4,0,8);
        ListShortcut? active=null;
        void EndCapture()
        {
            active=null;
            if(message.Parent is Controls.Panel parent)parent.Children.Remove(message);
            foreach(var (item,button) in buttons)
                button.Content=item.Gesture(Settings.Current) is {Length:>0} key?key:"Ingen";
            workspace.Player.SetPlaybackShortcut(ListShortcut.Listen.Gesture(Settings.Current));
        }
        reset.Click+=(_,_)=>{Change(Settings.Current.ListShortcuts.Clear);EndCapture();};
        foreach(var item in ListShortcut.All){
            var button=DialogFrame.Secondary("");
            buttons.Add(item,button);
            button.MinWidth=145;
            button.Margin=new SW.Thickness(8,3,0,3);
            SW.Automation.AutomationProperties.SetName(button,item.Title);
            var row=Row(Text(item.Title),button);
            panel.Children.Add(row);
            button.LostKeyboardFocus+=(_,_)=>{if(active==item)EndCapture();};
            button.Click+=(_,_)=>{
                if(active==item){EndCapture();return;}
                if(active!=null)EndCapture();
                button.Focus();
                active=item;
                button.Content="Tryck tangenter…";
                message.Text="Välj en bokstav, siffra, F1–F12, Mellanslag, Enter eller Delete, med eller utan Ctrl och Shift.";
                panel.Children.Insert(panel.Children.IndexOf(row)+1,message);
                message.Dispatcher.InvokeAsync(()=>message.BringIntoView());
            };
            button.PreviewKeyDown+=(_,e)=>{
                if(active!=item || e.Key==Input.Key.Tab)return;
                e.Handled=true;
                if(e.IsRepeat || e.Key is Input.Key.LeftCtrl or Input.Key.RightCtrl or Input.Key.LeftShift or Input.Key.RightShift)return;
                if(e.Key==Input.Key.Escape){EndCapture();return;}
                string key=ListShortcut.GestureFor(e.Key,Input.Keyboard.Modifiers);
                if(key=="" && e.Key!=Input.Key.Back){
                    message.Text="Tangenten är reserverad eller stöds inte. Välj en annan.";
                    return;
                }
                if(ListShortcut.Find(Settings.Current,key) is {} conflict && conflict!=item){
                    message.Text=$"{key} används redan för {conflict.Title}. Välj en annan kombination.";
                    return;
                }
                Change(()=>{
                    var overrides=Settings.Current.ListShortcuts;
                    if(key==item.Default)overrides.Remove(item.Id);
                    else overrides[item.Id]=key;
                });
                EndCapture();
            };
        }
        EndCapture();
        return panel;
    }
}
