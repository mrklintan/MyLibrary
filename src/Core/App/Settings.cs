using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using MyLibrary.Search;

namespace MyLibrary.App;

public record ColumnState(string Name, int Width, int Position, bool Hidden = false);
public record WindowPlacement(string Screen, double Left, double Top, double Width, double Height);
[JsonConverter(typeof(JsonStringEnumConverter<ThemeMode>))]
public enum ThemeMode { Light, Dark, System }
public class Settings
{
    const int CurrentSchema = 1;
    [JsonExtensionData]
    public Dictionary<string,JsonElement>? AdditionalSettings { get; set; }
    /// <summary>0 for files written before the settings window; <see cref="Migrate"/> raises it.</summary>
    public int SchemaVersion { get; set; }
    public ThemeMode Theme { get; set; }
    public string UiLanguage
    {
        get;
        set => field = value is "es" or "sv" ? value : "en";
    } = "en";
    /// <summary>Empty for the Windows accent colour, otherwise a colour as #RRGGBB.</summary>
    public string Accent { get; set; } = "";
    public int LogRetentionDays { get; set; } = 30;
    /// <summary>Empty for the QuickPlay copy next to the program.</summary>
    public string QuickPlayPath { get; set; } = "";
    /// <summary>Asks before Radera moves files from the main list to the Recycle Bin.</summary>
    public bool ConfirmDelete { get; set; } = true;
    public Dictionary<string,string> ListShortcuts { get; set; } = new();
    public int UndoDays { get; set; } = 7;
    public int UndoMegabytes { get; set; } = 500;
    /// <summary>Folder for undo.sqlite; empty for the data folder.</summary>
    public string UndoDirectory { get; set; } = "";
    public string DuplicateSearchField {get;set;}="Alla vanliga";
    public Dictionary<string,string> NamedTemplates {get;set;}=new();
    /// <summary>Last template used to name copies in Kopiera till mapp, in the TagFileNames format.</summary>
    public string CopyTemplate {get;set;}=MyLibrary.TagFileNames.FileNameTemplate.Default;
    /// <summary>Last templates used in Döp om filer från taggar and Läs taggar från filnamn.</summary>
    public string RenameTemplate {get;set;}=MyLibrary.TagFileNames.FileNameTemplate.Default;
    public string ImportTemplate {get;set;}=MyLibrary.TagFileNames.FileNameTemplate.ReadDefault;
    public string[] RepairFields {get;set;}=["Artist","Titel"];
    public string RepairRoot {get;set;}="";
    public bool DuplicateSearchRegex {get;set;}
    public Rectangle BatchBounds {get;set;}
    public bool BatchMaximized {get;set;}
    public Rectangle DuplicateBounds {get;set;}
    public bool DuplicateMaximized {get;set;}
    public List<ColumnState> DuplicateColumns {get;set;}=[];
    public bool ScanPaused { get; set; }
    public bool BackgroundScan { get; set; } = true;
    /// <summary>The applied theme: from <see cref="Theme"/>, or from Windows when it is followed.</summary>
    public bool Dark { get; set; }
    public bool Recursive { get; set; } = true;
    public string Folder { get; set; } = "";
    public string Text { get; set; } = "";
    public List<Rule> Rules { get; set; } = [];
    // Split, FloatBounds and Bounds are physical pixels from the WinForms window and are only read when migrating.
    // The WPF shell saves ShellPlacement and DockLayout in DIP.
    public int Split { get; set; } = 255;
    public List<string> HiddenLibraries { get; set; } = [];
    public Dictionary<string,string> RootNames { get; set; } = [];
    public bool AutoHideFolders { get; set; }
    public bool Floating { get; set; }
    public string DockLayout { get; set; } = "";
    public bool RibbonMinimized { get; set; }
    public Rectangle FloatBounds { get; set; } = new(100, 150, 320, 530);
    public Rectangle Bounds { get; set; } = new(120, 100, 1220, 760);
    public WindowPlacement? ShellPlacement { get; set; }
    public bool Maximized { get; set; }
    public int Tab { get; set; }
    public List<ColumnState> Columns { get; set; } = [];
    // Older files stored column widths in physical pixels; they are converted once when the list is first loaded.
    public bool ColumnsInDip { get; set; }
    public string Sort { get; set; } = "";
    public bool Descending { get; set; }
    public List<string> Expanded { get; set; } = [];
    public static Settings Load(string file)
    {
        try { return Read(file); } catch (JsonException) { return new(); }
    }
    // Strict variant for the shell: a damaged file is reported instead of being replaced by defaults on the next save.
    public static Settings Read(string file)
    {
        Settings settings;
        try { settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? throw new JsonException("Inställningsfilen är tom."); }
        catch (FileNotFoundException) { settings = new(); }
        settings.Migrate();
        return settings;
    }
    // Schema 1 replaced the light/dark switch with a theme mode; Dark keeps the applied theme for older readers.
    void Migrate()
    {
        ListShortcuts ??= new();
        if (SchemaVersion < 1) Theme = Dark ? ThemeMode.Dark : ThemeMode.Light;
        SchemaVersion = Math.Max(SchemaVersion, CurrentSchema);
    }
    public void Save(string file) { File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this)); File.Move(file + ".tmp", file, true); }
}

