namespace MyLibrary.Shell;

// Fluent.Ribbon's Swedish language leaves the ribbon display menu in English.
internal sealed class SwedishRibbonLocalization : Fluent.Localization.Languages.Swedish
{
    public override string MinimizeRibbon => "Minimera menyfliksområdet";
    public override string ExpandRibbon => "Expandera menyfliksområdet";
    public override string ShowRibbon => "Visa menyfliksområdet";
    public override string RibbonLayout => "Layout för menyfliksområdet";
    public override string DisplayOptionsButtonScreenTipTitle => "Visningsalternativ för menyfliksområdet";
    public override string DisplayOptionsButtonScreenTipText => "Ställ in hur menyfliksområdet visas.";
    public override string ScreenTipDisableReasonHeader => "Kommandot är inte tillgängligt just nu.";
    public override string ScreenTipF1LabelHeader => "Tryck på F1 för hjälp";
    public override string CustomizeStatusBar => "Anpassa statusfältet";
    public override string BackstageBackButtonUid => "Stäng Backstage";
}
