namespace MyLibrary.Shell.Workspace;

partial class LibraryWorkspace
{
    void OpenGenreCleanup()=>OpenGenreCleanupFor("");
    void OpenGenreCleanupFor(string initialKey)
    {
        var sources=Sources();
        bool updated=Dialogs.GenreCleanupWindow.Run(OwnerHandle,state.Dark,db,history,sources,InitialSource(sources,initialKey),
            source=>((ToolSource)source).Query());
        RefreshUndo();
        if(updated)ReloadFolderView();
    }
}
