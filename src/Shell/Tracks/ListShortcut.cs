using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using Icon = Wpf.Ui.Controls.SymbolRegular;

namespace MyLibrary.Shell.Tracks;

// Only overrides are saved. An empty override explicitly removes a default key.
internal sealed record ListShortcut(string Id,string TitleKey,Icon Symbol,Func<LibraryListViewModel,IRelayCommand> Command,string Default="")
{
    public string Title=>UiText.Current[TitleKey];
    internal static string DisplayGesture(string gesture)=>gesture.Replace("Mellanslag",UiText.Current["Space"]);
    internal static readonly ListShortcut
        Listen=new("Listen","Listen",Icon.Play24,m=>m.TogglePlaybackCommand,"Mellanslag"),
        Open=new("Open","Open",Icon.Open24,m=>m.OpenCommand,"Enter"),
        DjSet=new("DjSet","CreateDJSet",Icon.MusicNote224,m=>m.CreateDjSetCommand),
        Copy=new("Copy","Copy",Icon.Copy24,m=>m.CopyCommand,"Ctrl+C"),
        BatchEdit=new("BatchEdit","BatchEdit",Icon.Edit24,m=>m.BatchEditCommand,"Ctrl+Shift+E"),
        Edit=new("Edit","Edit",Icon.Edit24,m=>m.EditCommand,"F2"),
        Reveal=new("Reveal","ShowInFileExplorer",Icon.FolderOpen24,m=>m.RevealCommand),
        Rename=new("Rename","RenameText",Icon.Rename24,m=>m.RenameCommand),
        RenameFromTag=new("RenameFromTag","RenameFilesFromTags",Icon.TextEditStyle24,m=>m.RenameFromTagCommand),
        ImportFromName=new("ImportFromName","ReadTagsFromFileNames",Icon.TagSearch24,m=>m.ImportFromNameCommand),
        Delete=new("Delete","DeleteRecycleBin",Icon.Delete24,m=>m.DeleteCommand,"Delete"),
        RemoveLinks=new("RemoveLinks","RemoveFileLinkFromThisFolder",Icon.Delete24,m=>m.RemoveLinksCommand),
        Review=new("Review","ReviewDuplicateGroup",Icon.DocumentCopy24,m=>m.ReviewDuplicatesCommand),
        Refresh=new("Refresh","Refresh",Icon.ArrowClockwise24,m=>m.RefreshCommand,"F5");

    internal static readonly ListShortcut[] All=[Listen,Open,DjSet,Copy,Edit,Reveal,Rename,RenameFromTag,ImportFromName,Delete,RemoveLinks,Review,Refresh,BatchEdit];
    internal string Gesture(App.Settings state)=>state.ListShortcuts.GetValueOrDefault(Id)??
        (this==BatchEdit && state.ListShortcuts.Values.Contains(Default)?"":Default);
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
