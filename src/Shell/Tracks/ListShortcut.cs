using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using Icon = Wpf.Ui.Controls.SymbolRegular;

namespace MyLibrary.Shell.Tracks;

// Only overrides are saved. An empty override explicitly removes a default key.
internal sealed record ListShortcut(string Id,string Title,Icon Symbol,Func<LibraryListViewModel,IRelayCommand> Command,string Default="")
{
    internal static readonly ListShortcut
        Listen=new("Listen","Lyssna",Icon.Play24,m=>m.TogglePlaybackCommand,"Mellanslag"),
        Open=new("Open","Öppna",Icon.Open24,m=>m.OpenCommand,"Enter"),
        DjSet=new("DjSet","Skapa DJ set",Icon.MusicNote224,m=>m.CreateDjSetCommand),
        Copy=new("Copy","Kopiera",Icon.Copy24,m=>m.CopyCommand,"Ctrl+C"),
        Edit=new("Edit","Redigera",Icon.Edit24,m=>m.EditCommand,"F2"),
        Reveal=new("Reveal","Visa i Explorer",Icon.FolderOpen24,m=>m.RevealCommand),
        Rename=new("Rename","Döp om…",Icon.Rename24,m=>m.RenameCommand),
        RenameFromTag=new("RenameFromTag","Döp om filer från taggar…",Icon.TextEditStyle24,m=>m.RenameFromTagCommand),
        ImportFromName=new("ImportFromName","Läs taggar från filnamn…",Icon.TagSearch24,m=>m.ImportFromNameCommand),
        Delete=new("Delete","Radera (till papperskorgen)",Icon.Delete24,m=>m.DeleteCommand,"Delete"),
        RemoveLinks=new("RemoveLinks","Ta bort fillänk från denna mapp",Icon.Delete24,m=>m.RemoveLinksCommand),
        Review=new("Review","Granska dublettgrupp…",Icon.DocumentCopy24,m=>m.ReviewDuplicatesCommand),
        Refresh=new("Refresh","Uppdatera",Icon.ArrowClockwise24,m=>m.RefreshCommand,"F5");

    internal static readonly ListShortcut[] All=[Listen,Open,DjSet,Copy,Edit,Reveal,Rename,RenameFromTag,ImportFromName,Delete,RemoveLinks,Review,Refresh];
    internal string Gesture(App.Settings state)=>state.ListShortcuts.GetValueOrDefault(Id)??Default;
    internal static ListShortcut? Find(App.Settings state,string gesture)=>
        gesture.Length==0?null:All.FirstOrDefault(item=>item.Gesture(state)==gesture);

    internal static string GestureFor(Key key,ModifierKeys modifiers)
    {
        if((modifiers & ~(ModifierKeys.Control|ModifierKeys.Shift))!=0)return "";
        if(modifiers==ModifierKeys.Control && key is Key.A or Key.Z or Key.Y)return "";
        if(key==Key.F10 && modifiers==ModifierKeys.Shift)return "";
        string name=key switch{
            Key.Space=>"Mellanslag", Key.Enter=>"Enter", Key.Delete=>"Delete",
            >=Key.F1 and <=Key.F12 or >=Key.A and <=Key.Z=>key.ToString(),
            >=Key.D0 and <=Key.D9=>((int)key-(int)Key.D0).ToString(),
            _=>""
        };
        if(name.Length==0)return "";
        return (modifiers.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+(modifiers.HasFlag(ModifierKeys.Shift)?"Shift+":"")+name;
    }
}
