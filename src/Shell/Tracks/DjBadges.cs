using MyLibrary.Search;
using Media = System.Windows.Media;

namespace MyLibrary.Shell.Tracks;

// Data colours for DJ badges (Camelot wheel, mix styles and tempo difference); the text stays dark on the pastel fill.
internal static class DjBadges
{
    // Samples from the inner and outer rings of the Mixed In Key Camelot Wheel.
    static readonly string[][] rings = [
        ["B8FFDD","C6FFBA","D4F6A7","E6DDA7","F9BFAC","FEAEBA","F3AED2","DFAEEE","CDAFFF","C0CAFF","B4EBFF","AFFFFA"],
        ["8FFFC9","A4FF91","BAF073","D8CA73","F59A7C","FE7E92","EC7EB8","CC7EE4","B081FF","9BABFF","88E0FF","80FFF7"]];
    static readonly Media.Color[] styles=[Media.Colors.LightBlue,Media.Colors.PaleTurquoise,Media.Colors.LightSteelBlue,Media.Colors.LightCyan,
        Media.Colors.Gold,Media.Colors.Coral,Media.Colors.Plum,Media.Colors.Salmon,Media.Colors.HotPink];
    internal static readonly Media.Brush Text=Frozen(Media.Color.FromRgb(0x1A,0x1A,0x1A));
    internal const string BpmFormat="▲ +0.0' %';▼ −0.0' %';0.0' %'";
    internal const string EnergyFormat="▲ +0;▼ −0;0";
    public static Media.Color KeyColor(Camelot key) => (Media.Color)Media.ColorConverter.ConvertFromString("#"+rings[key.Mode=='A'?0:1][key.Number-1]);
    public static Media.Color? BadgeColor(string field,object? value)
    {
        if(field=="BPM-skillnad" && value is decimal diff)
            return Math.Abs(diff) switch { <=2=>Media.Colors.LightGreen,<=4=>Media.Colors.Khaki,<=6=>Media.Colors.Orange,_=>Media.Colors.LightCoral };
        string label=value?.ToString() ?? "";
        if(field=="Key" && Camelot.Parse(label) is {} key) return KeyColor(key);
        if(field=="Mix-stil" && Array.FindIndex(MixStyle.All,s=>s.Name==label) is >=0 and var index) return styles[index];
        return null;
    }
    public static Media.Brush Frozen(Media.Color color){var brush=new Media.SolidColorBrush(color);brush.Freeze();return brush;}
}
