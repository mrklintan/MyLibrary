using System.Security.Principal;
using System.Security.Cryptography;
using MyLibrary.App;
using System.Text;
using MyLibrary.Scanning;
using MyLibrary.Undo;

namespace MyLibrary.Data;

public partial class Library
{
    /// <summary>Undoes or redoes one recorded change. The file must look as it did after the change (size and stamp), so a
    /// file changed since is left alone. Returns the file's version where it now is, or a null version for folders.</summary>
    public RevertResult Revert(UndoItem item,bool redo,Action<string> recycle)
    {
        string from=redo?item.OldPath:item.NewPath,to=redo?item.NewPath:item.OldPath;
        void Expect(string path)
        {
            if(!File.Exists(path))throw new FileNotFoundException("Filen finns inte längre.",path);
            if(FileVersion.Read(path)!=new FileVersion(item.Stamp,item.Size))throw new IOException("Filen har ändrats sedan dess.");
        }
        switch(item.Kind){
            case UndoItem.TagKind:
                Expect(item.NewPath);
                if(File.GetAttributes(item.NewPath).HasFlag(FileAttributes.ReadOnly))throw new IOException("Filen är skrivskyddad.");
                if(item.Memberships!=null)return new(ReplayBatch(item,redo));
                return new(ReplaceTagFile(item.NewPath,item.Field,redo?item.Before:item.After,new(item.Stamp,item.Size),redo?item.After:item.Before).Version);
            case UndoItem.MoveKind:
                Expect(from);
                return new(FileVersion.Read(MoveFile(from,to)));
            case UndoItem.FolderKind:
                if(!Directory.Exists(from))throw new DirectoryNotFoundException("Mappen finns inte längre: "+from);
                Rename(from,Path.GetFileName(to),true);
                return new(Version:null);
            case UndoItem.RecycleKind when redo:
            {
                Expect(item.OldPath);
                using var c=Open();
                using var tx=c.BeginTransaction();
                var memberships=Recycle(c,item.OldPath,recycle);
                tx.Commit();
                return new(new FileVersion(DateTime.UtcNow.Ticks,item.Size),Memberships:memberships);
            }
            case UndoItem.RecycleKind:
                RecycleBinFile.Restore(item.OldPath,item.Size,item.Stamp);
                using(var c=Open())
                using(var tx=c.BeginTransaction()){
                    if(ContainsFolder(c,Path.GetDirectoryName(item.OldPath)!)){
                        Scanner.IndexFile(c,new FileInfo(item.OldPath));
                        if(item.Memberships!=null)Exec(c,"""
                            INSERT OR IGNORE INTO saved_members(view_id,path,group_no,marked)
                            SELECT v.id,$p0,json_extract(j.value,'$[1]'),json_extract(j.value,'$[2]')
                            FROM json_each($p1) j JOIN saved_views v ON v.restore_key=json_extract(j.value,'$[0]')
                            WHERE EXISTS(SELECT 1 FROM songs WHERE path=$p0)
                            """,item.OldPath,item.Memberships);
                    }
                    tx.Commit();
                }
                return new(FileVersion.Read(item.OldPath));
            case UndoItem.CopyKind when redo:
            {
                if(item.CopyHash==null)throw new IOException("Kopian saknar kontrollsumma i äldre historik. Kopiera filen på nytt.");
                var copy=new LibraryExport(this).CopyVerified(item.OldPath,Path.GetDirectoryName(item.NewPath)!,
                    Path.GetFileName(item.NewPath),expectedHash:item.CopyHash);
                return new(copy.Version,copy.Target,copy.Hash);
            }
            case UndoItem.CopyKind:
            {
                static string Digest(string path){
                    using var file=File.OpenRead(path);
                    return Convert.ToHexString(SHA256.HashData(file));
                }
                Expect(item.NewPath);
                // Old entries predate checksums. Only adopt a digest if the original still matches.
                string expected=item.CopyHash??Digest(item.OldPath);
                if(Digest(item.NewPath)!=expected)throw new IOException("Kopians innehåll stämmer inte. Filen lämnas kvar.");
                RecycleFile(item.NewPath,new(item.Stamp,item.Size),recycle);
                return new(new FileVersion(item.Stamp,item.Size),CopyHash:expected);
            }
            case UndoItem.DirKind when redo:
                Directory.CreateDirectory(item.NewPath);
                return new(Version:null);
            case UndoItem.DirKind:
                if(Directory.Exists(item.NewPath)){
                    if(Directory.EnumerateFileSystemEntries(item.NewPath).Any())throw new IOException("Mappen är inte tom.");
                    Directory.Delete(item.NewPath);
                }
                return new(Version:null);
            default: throw new ArgumentException("Okänd ändring: "+item.Kind);
        }
    }
}

/// <summary>Puts a file back from the current user's Recycle Bin on the file's drive, as Explorer's Återställ does.
/// Reads the $I entries in $Recycle.Bin directly instead of going through the Windows Shell, so it covers only the
/// current user's bin on local fixed drives; elsewhere the file is reported as missing from the Recycle Bin.</summary>
static class RecycleBinFile
{
    public static void Restore(string path,long size,long deleted)
    {
        if(File.Exists(path) || Directory.Exists(path))throw new IOException("Det finns redan en fil på den ursprungliga platsen.");
        string bin=Path.Combine(Path.GetPathRoot(path)!,"$Recycle.Bin",WindowsIdentity.GetCurrent().User!.Value);
        var match=(Directory.Exists(bin)?Directory.EnumerateFiles(bin,"$I*"):[])
            .Select(info=>(Info:info,Entry:Read(info)))
            .Where(x=>x.Entry is {} e && e.Size==size && e.Path.Equals(path,StringComparison.OrdinalIgnoreCase))
            .OrderBy(x=>Math.Abs(x.Entry!.Value.Deleted-deleted))
            .FirstOrDefault();
        if(match.Info==null)throw new FileNotFoundException("Filen finns inte i papperskorgen.",path);
        string data=Path.Combine(bin,"$R"+Path.GetFileName(match.Info)[2..]);
        if(!File.Exists(data))throw new FileNotFoundException("Filen finns inte i papperskorgen.",path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Move(data,path);
        File.Delete(match.Info);
    }

    // $I layout: version (1 or 2), size, deletion FILETIME, then the original path: fixed 260 chars in v1, counted in v2.
    static (long Size,long Deleted,string Path)? Read(string info)
    {
        try{
            using var reader=new BinaryReader(File.OpenRead(info),Encoding.Unicode);
            long version=reader.ReadInt64(),size=reader.ReadInt64(),filetime=reader.ReadInt64();
            int chars=version==2?reader.ReadInt32():260;
            string original=new string(reader.ReadChars(chars)).TrimEnd('\0');
            return (size,DateTime.FromFileTimeUtc(filetime).Ticks,original);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }
}
