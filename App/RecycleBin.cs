using System.Runtime.InteropServices;

namespace MyLibrary.App;

internal static class RecycleBin
{
    // IFileOperation slots follow shobjidl_core.h. Only single-file deletion is invoked.
    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Advise(); void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage(); void SetProgressDialog(); void SetProperties();
        void SetOwnerWindow(nint window);
        void ApplyPropertiesToItem(); void ApplyPropertiesToItems();
        void RenameItem(); void RenameItems(); void MoveItem(); void MoveItems();
        void CopyItem(); void CopyItems();
        void DeleteItem(nint item,nint sink);
        void DeleteItems(); void NewItem();
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,nint context,in Guid iid,
        out nint item);

    internal static void Send(string path,nint owner)
    {
        var clsid=new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");
        var op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid,true)!)!;
        try{
            SHCreateItemFromParsingName(path,0,new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),out var item);
            try{
                const uint recycleOnDelete=0x80000, addUndoRecord=0x20000000, noConfirmation=0x10, wantNukeWarning=0x4000;
                op.SetOwnerWindow(owner);
                op.SetOperationFlags(recycleOnDelete|addUndoRecord|noConfirmation|wantNukeWarning);
                op.DeleteItem(item,0);
                op.PerformOperations();
                op.GetAnyOperationsAborted(out bool aborted);
                if(aborted)throw new OperationCanceledException("Flytten till papperskorgen avbröts.");
            }finally{Marshal.Release(item);}
        }finally{Marshal.ReleaseComObject(op);}
    }
}

