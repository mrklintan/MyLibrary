namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    void OpenLinkRepair(long node,string? initialPath=null)
    {
        (state.RepairFields,var root)=Dialogs.LinkRepairDialog.Run(OwnerHandle,state.Dark,db,node,initialPath,state);
        if(root!=null)state.RepairRoot=root;
        ReloadFolderView();
    }
}