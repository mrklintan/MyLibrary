using System.Globalization;
using System.Text.RegularExpressions;

namespace MyLibrary.TagFileNames;

/// <summary>Windows naming rules shared by planning, copying and renaming.</summary>
public static class FileNames
{
    /// <summary>Longest folder or file name, in UTF-16 units, that Windows file systems accept.</summary>
    public const int MaxLength=255;

    public static readonly char[] Invalid=Path.GetInvalidFileNameChars();

    /// <summary>True for a reserved device name, also with an extension, such as <c>NUL.mp3</c>.</summary>
    public static bool Reserved(string name)=>
        Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³]) *(\.|$)",RegexOptions.IgnoreCase);

    /// <summary>Replaces characters that are not allowed in a name, including folder separators, with <c>_</c>.</summary>
    public static string Replace(string value)=>string.Concat(value.Select(c=>Array.IndexOf(Invalid,c)>=0?'_':c));

    /// <summary>Removes whitespace around the name and the spaces and dots Windows drops at its end.</summary>
    public static string Trim(string name)=>name.Trim().TrimEnd(' ','.');

    /// <summary>Shortens the stem on whole characters so stem and ending stay within <see cref="MaxLength"/>.</summary>
    public static string Fit(string stem,string ending,out bool shortened)
    {
        shortened=false;
        if(stem.Length+ending.Length<=MaxLength)return stem+ending;
        shortened=true;
        var info=new StringInfo(stem);
        int count=info.LengthInTextElements;
        string cut=stem;
        while(count>0 && cut.Length+ending.Length>MaxLength)cut=info.SubstringByTextElements(0,--count);
        return Trim(cut)+ending;
    }

    /// <summary>The name with the collision suffix <c> (n)</c>, still within the length limit.</summary>
    public static string Suffixed(string name,int number)=>
        Fit(Path.GetFileNameWithoutExtension(name),$" ({number}){Path.GetExtension(name)}",out _);
}
