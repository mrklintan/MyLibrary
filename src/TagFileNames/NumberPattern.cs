namespace MyLibrary.TagFileNames;

// A literal prefix, a single digit capture and an optional literal suffix.
public static class NumberPattern
{
    static (string Prefix,string Digits,string Suffix) Split(string pattern)
    {
        int start=pattern.IndexOfAny(['*','?','#']),end=pattern.IndexOf('#');
        return start<0 || end<0?("","",""):(pattern[..start],pattern[start..(end+1)],pattern[(end+1)..]);
    }

    public static bool Valid(string pattern)
    {
        var (_,digits,suffix)=Split(pattern);
        return (digits=="*#" || digits.Length>0 && digits[..^1].All(c=>c=='?'))
            && suffix.IndexOfAny(['*','?','#'])<0 && pattern.IndexOfAny(['%','\\'])<0;
    }

    internal static IEnumerable<(int End,string Number)> Matches(string pattern,string text,int at)
    {
        var (prefix,digits,suffix)=Split(pattern);
        if(!text.AsSpan(at).StartsWith(prefix,StringComparison.OrdinalIgnoreCase))yield break;
        int start=at+prefix.Length;
        for(int i=start;i<text.Length && char.IsAsciiDigit(text[i]);i++){
            int length=i+1-start;
            if(digits=="*#" || length==digits.Length){
                if(text.AsSpan(i+1).StartsWith(suffix,StringComparison.OrdinalIgnoreCase))
                    yield return (i+1+suffix.Length,text.Substring(start,length));
                if(digits!="*#")yield break;
            }
        }
    }

    internal static string RegexPart(string pattern,string group)
    {
        var (prefix,digits,suffix)=Split(pattern);
        string count=digits=="*#"?"+":"{"+digits.Length+"}";
        return System.Text.RegularExpressions.Regex.Escape(prefix)+$"(?<{group}>[0-9]{count})"+System.Text.RegularExpressions.Regex.Escape(suffix);
    }
}
