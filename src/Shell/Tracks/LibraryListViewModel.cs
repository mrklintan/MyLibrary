using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyLibrary.Shell.Tracks;

// The row the list commands act on: the clicked or current cell and the selected files.
internal sealed record ListTarget(string Path,string Field,string[] Files,bool Missing,bool AnyMissing,long? Collection,(long View,long Group)? Duplicate)
{
    public bool Single=>Files.Length==1 && !Missing;
}

// What the list commands do; LibraryWorkspace implements it and keeps the file, tag and tree logic.
internal interface ILibraryListActions
{
    bool CanEdit(string path,string field);
    bool CanTogglePlayback { get; }
    void Open(string path);
    void Copy(string[] files);
    void Edit(string path,string field);
    void Reveal(string path);
    void Rename(string path);
    void BatchEdit(string[] files);
    void RenameFromTag(string[] files);
    void ImportFromName(string[] files);
    void CreateDjSet(string path);
    void ReviewDuplicates(long view,long group);
    void RepairLink(long collection,string path);
    void RemoveLinks(long collection,string[] files);
    void Delete(string[] files);
    void Refresh();
    void TogglePlayback(string? path);
    void ToggleColumn(string name);
    void ShowError(string message);
}

// Commands for the library list's context menu and keyboard shortcuts.
internal sealed partial class LibraryListViewModel(ILibraryListActions actions) : ObservableObject
{
    [ObservableProperty] ListTarget? target;

    partial void OnTargetChanged(ListTarget? value)
    {
        foreach(var command in new IRelayCommand[]{OpenCommand,CopyCommand,BatchEditCommand,EditCommand,RevealCommand,RenameCommand,RenameFromTagCommand,ImportFromNameCommand,CreateDjSetCommand,
            ReviewDuplicatesCommand,RepairLinkCommand,RemoveLinksCommand,DeleteCommand,TogglePlaybackCommand})command.NotifyCanExecuteChanged();
    }

    void Run(Action action)
    {
        try { action(); } catch(Exception ex) { actions.ShowError(UiLabels.Diagnostic(ex.Message)); }
    }

    bool CanOpen()=>Target is {Single:true};
    [RelayCommand(CanExecute=nameof(CanOpen))] void Open()=>Run(()=>actions.Open(Target!.Files[0]));
    bool CanCopy()=>Target is {AnyMissing:false,Files.Length:>0};
    [RelayCommand(CanExecute=nameof(CanCopy))] void Copy()=>Run(()=>actions.Copy(Target!.Files));
    bool CanEdit()=>Target is {} target && actions.CanEdit(target.Path,target.Field);
    [RelayCommand(CanExecute=nameof(CanEdit))] void Edit()=>Run(()=>actions.Edit(Target!.Path,Target.Field));
    [RelayCommand(CanExecute=nameof(CanOpen))] void Reveal()=>Run(()=>actions.Reveal(Target!.Files[0]));
    [RelayCommand(CanExecute=nameof(CanOpen))] void Rename()=>Run(()=>actions.Rename(Target!.Files[0]));
    [RelayCommand(CanExecute=nameof(CanUseFiles))] void BatchEdit()=>Run(()=>actions.BatchEdit(Target!.Files));
    // Dead links among the selected files are skipped with a reason in the preview.
    bool CanUseFiles()=>Target is {Files.Length:>0};
    [RelayCommand(CanExecute=nameof(CanUseFiles))] void RenameFromTag()=>Run(()=>actions.RenameFromTag(Target!.Files));
    [RelayCommand(CanExecute=nameof(CanUseFiles))] void ImportFromName()=>Run(()=>actions.ImportFromName(Target!.Files));
    bool CanCreateDjSet()=>Target is {Missing:false};
    [RelayCommand(CanExecute=nameof(CanCreateDjSet))] void CreateDjSet()=>Run(()=>actions.CreateDjSet(Target!.Path));
    bool CanReviewDuplicates()=>Target?.Duplicate!=null;
    [RelayCommand(CanExecute=nameof(CanReviewDuplicates))] void ReviewDuplicates()=>Run(()=>actions.ReviewDuplicates(Target!.Duplicate!.Value.View,Target.Duplicate.Value.Group));
    bool CanRepairLink()=>Target is {Missing:true,Collection:not null};
    [RelayCommand(CanExecute=nameof(CanRepairLink))] void RepairLink()=>Run(()=>actions.RepairLink(Target!.Collection!.Value,Target.Path));
    bool CanRemoveLinks()=>Target?.Collection!=null;
    [RelayCommand(CanExecute=nameof(CanRemoveLinks))] void RemoveLinks()=>Run(()=>actions.RemoveLinks(Target!.Collection!.Value,Target.Files));
    // Radera moves real files to the Recycle Bin, so it is offered outside own libraries only, where Delete would be read as removing links.
    bool CanDelete()=>Target is {AnyMissing:false,Collection:null,Files.Length:>0};
    [RelayCommand(CanExecute=nameof(CanDelete))] void Delete()=>Run(()=>actions.Delete(Target!.Files));
    [RelayCommand] void Refresh()=>Run(actions.Refresh);
    bool CanTogglePlayback()=>actions.CanTogglePlayback && Target?.Missing!=true;
    [RelayCommand(CanExecute=nameof(CanTogglePlayback))] void TogglePlayback()=>Run(()=>actions.TogglePlayback(Target?.Path));
    [RelayCommand] void ToggleColumn(string name)=>Run(()=>actions.ToggleColumn(name));

    // Enter repairs a dead link in an own library and opens the file otherwise; a missing file elsewhere shows why it cannot open.
    internal bool Activate()
    {
        if(Execute(RepairLinkCommand) || Execute(OpenCommand))return true;
        if(Target is not {Missing:true} target)return false;
        Run(()=>actions.Open(target.Path));
        return true;
    }

    internal static bool Execute(IRelayCommand command)
    {
        if(!command.CanExecute(null))return false;
        command.Execute(null);
        return true;
    }
}
