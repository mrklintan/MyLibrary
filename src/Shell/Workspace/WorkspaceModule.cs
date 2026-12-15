using Microsoft.Extensions.DependencyInjection;
using MyLibrary.App;
using MyLibrary.Audio;
using MyLibrary.Data;
using MyLibrary.Scanning;
using MyLibrary.Shell.Settings;

namespace MyLibrary.Shell.Workspace;

internal static class WorkspaceModule
{
    public static IServiceCollection AddLibraryModule(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var library=new Library(provider.GetRequiredService<AppPaths>().Database);
            library.Init();
            return library;
        });
        services.AddSingleton<ILibrary>(provider=>provider.GetRequiredService<Library>());
        services.AddSingleton<IScanner,Scanner>();
        services.AddSingleton<ILibraryExport,LibraryExport>();
        return services;
    }

    public static IServiceCollection AddAudioModule(this IServiceCollection services) =>
        services.AddSingleton<Func<IPreviewAudio>>(() => PreviewAudio.Create());

    public static IServiceCollection AddWorkspaceModule(this IServiceCollection services)
    {
        services.AddSingleton(provider=>{
            var settings=provider.GetRequiredService<ISettingsService>();
            return new LibraryWorkspace(provider.GetRequiredService<ILibrary>(),provider.GetRequiredService<IScanner>(),
                provider.GetRequiredService<ILibraryExport>(),provider.GetRequiredService<Func<IPreviewAudio>>(),settings.Path,settings.Current);
        });
        services.AddSingleton<IWorkspace>(provider=>provider.GetRequiredService<LibraryWorkspace>());
        return services;
    }
}
