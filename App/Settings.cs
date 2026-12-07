using System.Text.Json;
using MyLibrary.Search;

namespace MyLibrary.App;

public record ColumnState(string Name, int Width, int Position, bool Hidden = false);
public class Settings
{
    public string DuplicateSearchField {get;set;}="Alla vanliga";
    public string[] RepairFields {get;set;}=["Artist","Titel"];
    public string RepairRoot {get;set;}="";
    public bool DuplicateSearchRegex {get;set;}
    public Rectangle DuplicateBounds {get;set;}
    public bool DuplicateMaximized {get;set;}
    public List<ColumnState> DuplicateColumns {get;set;}=[];
    public bool ScanPaused { get; set; }
    public bool BackgroundScan { get; set; } = true;
    public bool Dark { get; set; }
    public bool Recursive { get; set; } = true;
    public string Folder { get; set; } = "";
    public string Text { get; set; } = "";
    public List<Rule> Rules { get; set; } = [];
    public int Split { get; set; } = 255;
    public Dictionary<string,string> RootNames { get; set; } = [];
    public bool AutoHideFolders { get; set; }
    public bool Floating { get; set; }
    public Rectangle FloatBounds { get; set; } = new(100, 150, 320, 530);
    public Rectangle Bounds { get; set; } = new(120, 100, 1220, 760);
    public bool Maximized { get; set; }
    public int Tab { get; set; }
    public List<ColumnState> Columns { get; set; } = [];
    public string Sort { get; set; } = "";
    public bool Descending { get; set; }
    public List<string> Expanded { get; set; } = [];
    public static Settings Load(string file)
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new(); } catch (FileNotFoundException) { return new(); } catch (JsonException) { return new(); }
    }
    public void Save(string file) { File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this)); File.Move(file + ".tmp", file, true); }
}

