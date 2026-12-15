using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using MyLibrary.Shell.Workspace;
using MyLibrary.Shell.Navigation;

namespace MyLibrary.Shell;

internal static class DesktopBootstrap
{
    internal static IHost CreateHost(AppPaths paths)
    {
        Directory.CreateDirectory(paths.Directory);
        var builder=Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args=[],
            ContentRootPath=AppContext.BaseDirectory
        });
        builder.Services.AddSingleton(paths);
        builder.Services.AddSettingsModule().AddLibraryModule().AddAudioModule().AddThemeModule().AddWorkspaceModule().AddNavigationModule().AddShellModule();
        return builder.Build();
    }

    static IServiceCollection AddShellModule(this IServiceCollection services)
    {
        services.AddSingleton<ShellViewModel>().AddSettingsWindow();
        services.AddSingleton<ShellWindow>();
        return services;
    }
}
