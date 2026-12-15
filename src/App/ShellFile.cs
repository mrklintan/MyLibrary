using System.Runtime.InteropServices;
using System.Text;

namespace MyLibrary.App;

internal static class ShellFile
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern uint GetShortPathNameW(string path,StringBuilder? buffer,uint capacity);

    internal static string ForOpen(string path)
    {
        if(path.Length<260)return path;
        // Legacy handlers may shorten the entire path. Retain the leaf exactly as indexed.
        string directory=Path.GetDirectoryName(path)!;
        string extended=directory.StartsWith(@"\\?\")?directory:directory.StartsWith(@"\\")?
            @"\\?\UNC\"+directory[2..]:@"\\?\"+directory;
        uint capacity=GetShortPathNameW(extended,null,0);
        if(capacity==0)return path;
        var buffer=new StringBuilder(checked((int)capacity));
        uint length=GetShortPathNameW(extended,buffer,capacity);
        if(length==0 || length>=capacity)return path;
        string parent=buffer.ToString();
        if(parent.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase))parent=@"\\"+parent[8..];
        else if(parent.StartsWith(@"\\?\"))parent=parent[4..];
        var mixed=Path.Combine(parent,Path.GetFileName(path));
        return mixed.Length<260?mixed:path;
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHParseDisplayName(string name,nint context,out nint pidl,uint flags,out uint attributes);
    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellFolder
    {
        void ParseDisplayName(nint owner,nint context,[MarshalAs(UnmanagedType.LPWStr)] string name,
            nint eaten,out nint child,nint attributes);
    }

    [DllImport("shell32.dll",ExactSpelling=true,PreserveSig=false)]
    static extern void SHBindToObject(nint parent,nint item,nint context,in Guid iid,out IShellFolder folder);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern nint ILCombine(nint parent,nint child);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern int SHOpenFolderAndSelectItems(nint folder,uint count,in nint child,uint flags);

    static nint ParseChild(nint folder,string name)
    {
        SHBindToObject(0,folder,0,typeof(IShellFolder).GUID,out var shellFolder);
        try{
            shellFolder.ParseDisplayName(0,0,name,0,out var child,0);
            return child;
        }finally{Marshal.ReleaseComObject(shellFolder);}
    }

    // Parsing a complete path at MAX_PATH can silently produce an absolute PIDL of 8.3 aliases.
    // Parse a short prefix, then bind each remaining directory by its original component name.
    internal static nint ExplorerFolder(string directory)
    {
        var remaining=new Stack<string>();
        string prefix=directory;
        while(prefix.Length>=260 && Path.GetDirectoryName(prefix) is {} parent){
            remaining.Push(Path.GetFileName(prefix));
            prefix=parent;
        }
        Marshal.ThrowExceptionForHR(SHParseDisplayName(prefix,0,out var folder,0,out _));
        try{
            foreach(var name in remaining){
                nint child=ParseChild(folder,name);
                try{
                    nint combined=ILCombine(folder,child);
                    if(combined==0)throw new OutOfMemoryException();
                    Marshal.FreeCoTaskMem(folder);
                    folder=combined;
                }finally{Marshal.FreeCoTaskMem(child);}
            }
            return folder;
        }catch{Marshal.FreeCoTaskMem(folder);throw;}
    }

    internal static void Reveal(string path)
    {
        if(!File.Exists(path))throw new FileNotFoundException("Filen finns inte längre.",path);
        nint folder=ExplorerFolder(Path.GetDirectoryName(path)!);
        try{
            nint child=ParseChild(folder,Path.GetFileName(path));
            try{Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(folder,1,in child,0));}
            finally{Marshal.FreeCoTaskMem(child);}
        }finally{Marshal.FreeCoTaskMem(folder);}
    }
}
