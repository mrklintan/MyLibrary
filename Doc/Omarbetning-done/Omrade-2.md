# Område 2 – WPF-skal (historik)

Status: Klart och godkänt av användaren. Release `Release\omrade-2\MyLibrary.exe`.

## Mål
Ett nytt huvudfönster i WPF som senare områden fylls in i, medan den gamla WinForms-Desk tillfälligt hostas inuti så att appen går att använda hela tiden.

## Genomfört
- WPF-UI 4.3.0 (Fluent), Fluent.Ribbon, AvalonDock, CommunityToolkit.Mvvm 8.4.2 och Microsoft.Extensions.Hosting 10.0.15. Varje modul har en egen `AddXxxModule()`.
- Mappträdet ligger i AvalonDock och kan dockas, auto-döljas och frigöras. En trasig sparad layout faller tillbaka på standardlayouten.
- Ribbonen har svenska texter via `SwedishRibbonLocalization` och unika KeyTips. Frigör/Docka mappar har KeyTip F.
- Ljust och mörkt tema via centrala ResourceDictionaries och DynamicResource, med mörk titelrad. Temaväxlingen ligger i Visa-fliken. Valet sparas i `settings.json`, och ljust tema är standard för nya användare.
- PerMonitorV2 och DIP-layout, kontrollerat av `WpfDpiChecks` vid 100–200 % skalning.
- Regelinmatningen i Avancerad sökning är `RuleInput`. De dolda WinForms-kontrollerna är borttagna.
- Kolumnbredder sparas i DIP. Äldre pixelvärden migreras en gång via flaggan `ColumnsInDip`.
- Den gamla dockningen och RibbonStrip är borttagna ur Desk. `WpfShellChecks` kör Desk som i det nya skalet.

## Designbyte under området
Den första versionen hade en egen knapprad och egen dockningskod med Grid, GridSplitter, Popup och ett flytande fönster. Användaren påpekade att det var egen kod. Den ersattes av etablerade bibliotek, Fluent.Ribbon och AvalonDock, enligt skillen reuse-libraries-and-real-ux.

## Granskning
Området godkändes efter 3 iterationer. Blockerande fynd per iteration: 5 → 0 → 0. Alla fynd finns i [README.md](README.md) under "Historik: område 2".

## Tillägg efter godkännande
Användaren beställde en UX-ändring: Spelaren får en egen dockningspanel i AvalonDock som kan dockas, frigöras och auto-döljas, och placeringen sparas mellan starter. Release `omrade-2` byggs om med ändringen.

## Regler som infördes
- Testerna startar appen med `--data-directory`.
- Agenterna skickar inga globala tangenttryck och tar inga helskärmsbilder. De använder UI Automation och fångar bara appens eget fönster.
- Alla agenter följer skills från `better-csharp-apps.agent.md`: csharp-regression-safety, systematic-dotnet-debugging, project-planning-memory, agent-team-workflow och dpi-aware-apps. Vid konflikt gäller `mylibrary-agentflode`.

## Ej verifierat
Fysisk bland-DPI, ändrad Windows-skalning, RDP och visuell kontroll av KeyTips. Användaren testar det manuellt.

## Fynd som överförts till senare områden
- **Område 2 Kod K3** (fasta pixelmått i dialoger) och **K5** (DjSetForm kopierar kolumnbredder före migreringen). Målområde för varje fynd finns i README.md.
