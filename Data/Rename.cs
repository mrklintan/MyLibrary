using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace MyLibrary.Data;

public partial class Library
{
    // Directory.Move rejects some case-only renames. MoveFileEx handles them on NTFS.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existing, string destination, uint flags);

    public static string Rebase(string path, string source, string destination)
    {
        if (path.Equals(source, StringComparison.OrdinalIgnoreCase)) return destination;
        return path.StartsWith(Prefix(source), StringComparison.OrdinalIgnoreCase)
            ? destination + path[source.Length..] : path;
    }

    public string Rename(string source, string newName, bool folder)
    {
        var parent = Path.GetDirectoryName(source) ?? throw new IOException("En enhet kan inte döpas om.");
        if (string.IsNullOrWhiteSpace(newName) || newName.EndsWith('.') || newName.EndsWith(' ') ||
            newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Regex.IsMatch(newName, @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase))
            throw new IOException("Ange ett giltigt Windows-namn.");
        if (!folder && !Path.GetExtension(newName).Equals(Path.GetExtension(source),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Behåll filens ursprungliga filändelse.");
        string dest = Path.Combine(parent, newName);
        if (dest == source) return source;

        using var c = Open();
        using var tx = c.BeginTransaction();
        if (folder)
        {
            c.CreateFunction<string,string>("rebase", path => Rebase(path,source,dest));
            Exec(c,"UPDATE roots SET path=rebase(path) WHERE path<>rebase(path) COLLATE BINARY");
            Exec(c,"UPDATE folders SET path=rebase(path), parent=rebase(parent) WHERE path<>rebase(path) COLLATE BINARY");
            Exec(c,"UPDATE songs SET path=rebase(path), dir=rebase(dir) WHERE dir<>rebase(dir) COLLATE BINARY");
        }
        else
        {
            if(MyLibrary.Scanning.Scanner.IsWave(source))Exec(c,"UPDATE songs SET title=$p0 WHERE path=$p1",Path.GetFileNameWithoutExtension(newName),source);
            Exec(c,"UPDATE songs SET path=$p0,name=$p1,common=norm($p1||' '||artist||' '||title||' '||album) WHERE path=$p2",dest,newName,source);
        }
        if (!MoveFileEx(source,dest,0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try { tx.Commit(); }
        catch {
            if (!MoveFileEx(dest,source,0)) throw new IOException($"Namnbytet lyckades på disken men indexet kunde inte sparas. Ny sökväg: {dest}");
            throw;
        }
        return dest;
    }
}
