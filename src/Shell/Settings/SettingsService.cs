using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using LibrarySettings = MyLibrary.App.Settings;

namespace MyLibrary.Shell.Settings;

internal interface ISettingsService
{
    LibrarySettings Current { get; }
    string Path { get; }
    void Save();
}

internal sealed class SettingsService : ISettingsService
{
    readonly ILogger<SettingsService> logger;
    public LibrarySettings Current { get; }
    public string Path { get; }

    public SettingsService(AppPaths paths,ILogger<SettingsService> logger)
    {
        this.logger=logger;
        Path=paths.Settings;
        Current=LibrarySettings.Read(Path);
    }

    public void Save()
    {
        try { Current.Save(Path); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex,"Kunde inte spara inställningar i {SettingsPath}",Path);
            throw;
        }
    }
}

internal static class SettingsModule
{
    public static IServiceCollection AddSettingsModule(this IServiceCollection services) =>
        services.AddSingleton<ISettingsService,SettingsService>();
}
