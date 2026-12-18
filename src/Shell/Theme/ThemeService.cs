using Microsoft.Extensions.DependencyInjection;
using MyLibrary.App;
using MyLibrary.Shell.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using WpfWindow = System.Windows.Window;
using AvalonDock;
using AvalonDock.Themes;
using AvalonDock.Themes.VS;

namespace MyLibrary.Shell.Theme;

/// <summary>A fixed accent colour offered in Inställningar; an empty value means the Windows accent.</summary>
internal sealed record AccentChoice(string Name,string Value)
{
    public System.Windows.Media.Brush Swatch=>new System.Windows.Media.SolidColorBrush(Value==""
        ? Wpf.Ui.Appearance.ApplicationAccentColorManager.GetColorizationColor()
        : (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(Value));
}

internal interface IThemeService
{
    bool IsDark { get; }
    MyLibrary.App.ThemeMode Mode { get; }
    string Accent { get; }
    event Action? Changed;
    void Apply(MyLibrary.App.ThemeMode mode,string accent);
    void ApplyWindow(WpfWindow window);
    void ApplyDocking(DockingManager manager);
}

internal sealed class ThemeService : IThemeService,IDisposable
{
    // WPF-UI derives its accent shades from one colour, and the ribbon and AvalonDock read the WPF-UI accent (Components.xaml).
    internal static IReadOnlyList<AccentChoice> Accents=>[new(UiText.Current["WindowsAccentColor"],""),new(UiText.Current["Blue"],"#0078D4"),new(UiText.Current["Green"],"#107C10"),
        new(UiText.Current["Purple"],"#8764B8"),new(UiText.Current["Red"],"#C42B1C"),new(UiText.Current["Orange"],"#CA5010"),new(UiText.Current["Teal"],"#038387")];
    sealed class ComponentDockTheme(System.Windows.ResourceDictionary resources) : DictionaryTheme(resources);
    readonly ISettingsService settings;
    DockingManager? docking;
    System.Windows.ResourceDictionary Components=>System.Windows.Application.Current.Resources.MergedDictionaries
        .Single(dictionary=>dictionary.Source?.OriginalString.EndsWith("Themes/Components.xaml",StringComparison.Ordinal)==true);
    public bool IsDark => settings.Current.Dark;
    public MyLibrary.App.ThemeMode Mode => settings.Current.Theme;
    public string Accent => settings.Current.Accent;
    public event Action? Changed;

    public ThemeService(ISettingsService settings)
    {
        this.settings=settings;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged+=SystemChanged;
    }

    // Windows reports a changed app theme or accent colour as a General preference change.
    void SystemChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if(e.Category!=Microsoft.Win32.UserPreferenceCategory.General || System.Windows.Application.Current is not {} app)return;
        app.Dispatcher.BeginInvoke(()=>{
            if(Mode==MyLibrary.App.ThemeMode.System && SystemDark()!=IsDark)Apply(Mode,Accent);
            else if(Accent=="")ApplicationAccentColorManager.ApplySystemAccent();
        });
    }

    internal static bool SystemDark()
    {
        using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light==0;
    }

    public void Apply(MyLibrary.App.ThemeMode mode,string accent)
    {
        bool dark=mode switch{MyLibrary.App.ThemeMode.Dark=>true,MyLibrary.App.ThemeMode.System=>SystemDark(),_=>false};
        // A hand-edited or unknown accent falls back to the Windows accent instead of stopping the start.
        if(!Accents.Any(choice=>choice.Value==accent))accent="";
        settings.Current.Theme=mode;settings.Current.Accent=accent;settings.Current.Dark=dark;
        var theme=dark?ApplicationTheme.Dark:ApplicationTheme.Light;
        // The WPF-UI theme dictionary resolves accent colours statically when it loads, so a fixed accent is set before the theme.
        if(accent!="")ApplicationAccentColorManager.Apply((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accent),theme);
        ApplicationThemeManager.Apply(theme,WindowBackdropType.None,accent=="");
        var merged=System.Windows.Application.Current.Resources.MergedDictionaries;
        var previous=Components;
        var resources=new System.Windows.ResourceDictionary {
            Source=new Uri("pack://application:,,,/MyLibrary;component/Shell/Themes/Components.xaml")
        };
        resources.MergedDictionaries[0].Source=new Uri(
            $"pack://application:,,,/Fluent;component/Themes/Themes/{(dark?"Dark":"Light")}.Cobalt.xaml");
        merged.Remove(previous);merged.Add(resources);
        var componentTheme=dark?(DictionaryTheme)new VS2022DarkTheme():new VS2022LightTheme();
        if(resources.MergedDictionaries.Count>1)resources.MergedDictionaries.RemoveAt(1);
        resources.MergedDictionaries.Add(componentTheme.ThemeResourceDictionary);
        if(docking!=null)docking.Theme=new ComponentDockTheme(resources);
        foreach(WpfWindow window in System.Windows.Application.Current.Windows)ApplyWindow(window);
        Changed?.Invoke();
    }

    public void ApplyDocking(DockingManager manager)
    {
        docking=manager;
        manager.Theme=new ComponentDockTheme(Components);
        manager.LayoutFloatingWindowControlCreated+=(_,e)=>
        {
            var window=e.LayoutFloatingWindowControl;
            window.SourceInitialized+=(_,_)=>ApplyWindow(window);
            ApplyWindow(window);
        };
    }

    public void ApplyWindow(WpfWindow window)=>WindowTheme.Apply(window,IsDark);

    public void Dispose()=>Microsoft.Win32.SystemEvents.UserPreferenceChanged-=SystemChanged;
}

// Window chrome for the shell and for dialogs that are opened outside the DI graph.
internal static class WindowTheme
{
    public static void Apply(WpfWindow window,bool dark)
    {
        window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty,"SolidBackgroundFillColorBaseBrush");
        window.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty,"TextFillColorPrimaryBrush");
        if(dark)WindowBackgroundManager.ApplyDarkThemeToWindow(window);
        else WindowBackgroundManager.RemoveDarkThemeFromWindow(window);
    }

    // A placed dialog keeps the position it restored from settings instead of centring on its owner.
    public static bool? ShowDialog(WpfWindow dialog,nint owner,bool dark,bool placed=false)
    {
        new System.Windows.Interop.WindowInteropHelper(dialog).Owner=owner;
        if(!placed)dialog.WindowStartupLocation=owner==0?System.Windows.WindowStartupLocation.CenterScreen:System.Windows.WindowStartupLocation.CenterOwner;
        dialog.ShowInTaskbar=false;
        dialog.SourceInitialized+=(_,_)=>Apply(dialog,dark);
        return dialog.ShowDialog();
    }
}

internal static class ThemeModule
{
    public static IServiceCollection AddThemeModule(this IServiceCollection services) =>
        services.AddSingleton<IThemeService,ThemeService>();
}
