using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.UI;
namespace MyLibrary;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--search-api"]) { Environment.ExitCode = SearchApi.Run(); return; }
        ApplicationConfiguration.Initialize();
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyLibrary");
        Directory.CreateDirectory(dir);
        try
        {
            var db = new Library(Path.Combine(dir, "library.sqlite")); db.Init();
            string settings=Path.Combine(dir,"settings.json");
            AppTheme.SetWindowsMode(Settings.Load(settings).Dark);
            Application.Run(new Desk(db,settings));
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "MyLibrary", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
