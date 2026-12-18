using MyLibrary.Undo;

namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    void ReviewDuplicateGroup(long view,long group)=>Dialogs.DuplicateReviewWindow.Run(OwnerHandle,state.Dark,db,view,group,state,settingsPath,
        OpenFile,recycled=>{
            Record(UndoItem.RecycleKind,RecycleTitle(recycled.Select(file=>file.Path).ToArray()),
                recycled.Select(file=>UndoItem.Recycled(file.Path,file.Size,file.Memberships)).ToArray());
            BuildTree();ReloadFolderView();
        });
}
