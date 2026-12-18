using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MyLibrary.Shell.Settings;
using MyLibrary.Shell.Theme;
using SW = System.Windows;

namespace MyLibrary.Shell;

public partial class DesktopApplication : SW.Application
{
    IHost? host;
    int exitCode;
    public DesktopApplication()
    {
        DisabledControls.Register();
        InitializeComponent();
    }
    internal AppPaths? Paths { get; init; }
    internal string[] Arguments { get; init; }=[];

    protected override async void OnStartup(SW.StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            host=DesktopBootstrap.CreateHost(Paths??AppPaths.FromArguments(Arguments));
            await host.StartAsync();
            var settings=host.Services.GetRequiredService<ISettingsService>();
            UiText.Current.Apply(settings.Current.UiLanguage);
            host.Services.GetRequiredService<IThemeService>().Apply(settings.Current.Theme,settings.Current.Accent);
            CleanupLogs(host.Services.GetRequiredService<AppPaths>(),settings.Current.LogRetentionDays);
            MainWindow=host.Services.GetRequiredService<ShellWindow>();
            MainWindow.Closed+=OnMainWindowClosed;
            MainWindow.Show();
        }
        catch(Exception ex)
        {
            exitCode=1;
            host?.Services.GetService<ILogger<DesktopApplication>>()?.LogCritical(ex,"MyLibrary kunde inte starta");
            var window=new StartupErrorWindow(ex);
            MainWindow=window;
            MainWindow.Closed+=OnMainWindowClosed;
            window.Show();
        }
    }

    // An old log that cannot be removed must never stop the start.
    void CleanupLogs(AppPaths paths,int days)
    {
        try { MyLibrary.App.IssueLog.Cleanup(paths.Directory,days); }
        catch(Exception ex) { host?.Services.GetService<ILogger<DesktopApplication>>()?.LogWarning(ex,"Kunde inte rensa felloggar"); }
    }

    async void OnMainWindowClosed(object? sender,EventArgs e)
    {
        try
        {
            if(host!=null)await host.StopAsync();
        }
        finally
        {
            host?.Dispose();
            host=null;
            Shutdown(exitCode);
        }
    }
}
