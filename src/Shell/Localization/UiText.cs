using System.Globalization;
using System.Resources;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Data;

namespace MyLibrary.Shell;

internal sealed record LanguageChoice(string Code,string Name,string Culture,string Handbook);

internal sealed class UiText : ObservableObject
{
    internal static IReadOnlyList<LanguageChoice> Languages { get; }=[
        new("en","English","en-US","handbook_en.html"),
        new("es","Español","es-ES","Manual_es.html"),
        new("sv","Svenska","sv-SE","Handbok_sv.html")
    ];
    public static UiText Current { get; }=new();
    internal static ResourceManager Resources { get; }=new("MyLibrary.Shell.Localization.Strings",typeof(UiText).Assembly);

    LanguageChoice language=Languages[0];
    public string CultureName=>language.Culture;
    internal static CultureInfo DisplayCulture=>CultureInfo.GetCultureInfo(Current.CultureName);
    internal static string Format(string key,params object[] values)=>string.Format(DisplayCulture,Current[key],values);
    public string this[string key]=>Resources.GetString(key,CultureInfo.GetCultureInfo(language.Code))
        ?? throw new MissingManifestResourceException(key);

    internal static Binding Bind(string key)=>new($"[{key}]"){Source=Current,Mode=BindingMode.OneWay};

    internal void Apply(string code)
    {
        language=Languages.FirstOrDefault(item=>item.Code==code)??Languages[0];
        // An async startup or a dispatcher callback can restore its captured culture.
        // Keep resource lookup tied to the selection even across those boundaries.
        CultureInfo.DefaultThreadCurrentUICulture=CultureInfo.GetCultureInfo(language.Culture);
        Fluent.RibbonLocalization.Current.Localization=language.Code switch {
            "sv"=>new SwedishRibbonLocalization(),
            "es"=>new Fluent.Localization.Languages.Spanish(),
            _=>new Fluent.Localization.Languages.English()
        };
        OnPropertyChanged(nameof(CultureName));
        OnPropertyChanged(Binding.IndexerName);
    }
}
