
namespace MyLibrary.Shell.Tracks;

internal static class MediaColumns
{
    internal static string Format(string column,long value)=>column switch{
        "Storlek" when value>=1024*1024=>string.Create(UiText.DisplayCulture,$"{value/(1024m*1024):N1} MB"),
        "Storlek" when value>=1024=>string.Create(UiText.DisplayCulture,$"{value/1024m:N1} kB"),
        "Storlek"=>string.Create(UiText.DisplayCulture,$"{value:N0} B"),
        "Längd" when value<0=>"",
        "Längd" when value>=3600=>$"{value/3600}:{value/60%60:00}:{value%60:00}",
        "Längd" when value>=60=>$"{value/60}:{value%60:00}",
        "Längd"=>$"{value:00}",
        "Ändrad" or "Skapad"=>new DateTime(value,DateTimeKind.Utc).ToLocalTime().ToString("g",UiText.DisplayCulture),
        _=>value.ToString()
    };
}
