namespace MyLibrary.Shell.Settings;

internal sealed record AppPaths(string Directory)
{
    public string Database => Path.Combine(Directory,"library.sqlite");
    public string Settings => Path.Combine(Directory,"settings.json");
    public string Logs => Path.Combine(Directory,MyLibrary.App.IssueLog.FolderName);

    public static AppPaths FromArguments(string[] args) => args switch
    {
        [] => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MyLibrary")),
        ["--data-directory",var directory] when !string.IsNullOrWhiteSpace(directory) => new(Path.GetFullPath(directory)),
        _ => throw new ArgumentException("Använd MyLibrary.exe [--data-directory <datamapp>] eller --search-api.")
    };
}
