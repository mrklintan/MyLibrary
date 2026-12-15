# Omskrivningsplan – MyLibrary WinForms → WPF

Ägare: Planeraren. Uppdateras vid varje KLART-rapport och vid beslut.
Arbetsflöde: `.agents/skills/mylibrary-agentflode/SKILL.md` (Kodare, Kodgranskare, UX-granskare).

## Mål
Skriva om MyLibrary från WinForms till WPF i stora sammanhängande områden. Varje område levereras komplett med gränssnitt, ViewModel, logik, tester och dokumentation. En samlad avstämning med användaren görs per område.

## Låsta beslut
- UI byggs i WPF med WPF-UI (Fluent), Fluent.Ribbon, AvalonDock, CommunityToolkit.Mvvm och Microsoft.Extensions.Hosting/DI. Varje modul registreras med en egen `AddXxxModule()`.
- Hela gränssnittet ska ha ett konsekvent mörkt tema enligt wpf-dark-theme. Det går att växla mellan ljust och mörkt tema. Valet sparas i `settings.json` och ljust tema är standard för nya användare. Temaväxlingen ligger i ribbonens Visa-flik.
- Appen följer dpi-aware-apps: PerMonitorV2, inga fasta pixelmått och ingen utskuren text vid 100–200 % skalning. Utskuren text räknas som ett blockerande fynd.
- Testerna behåller Checks-harnessen (`Checks/Program.cs`-grupper). Inget nytt testramverk läggs till.
- Arbetet utgår från den aktuella arbetskopian, inklusive ocommittade och ospårade filer (DJ-set, player/Audio). Ingen push, inga PR:er och ingen uppladdning.
- Användardata och kontrakt bevaras: `%LOCALAPPDATA%\MyLibrary\library.sqlite`, `settings.json`, `settings.json.scan`, `--search-api` (PowerShell-modulen) och QuickPlay-pipen/processtarten.
- Agenterna skickar aldrig globala tangenttryck och tar aldrig helskärmsbilder. Appen startas med `--data-directory` vid test.
- Varje område avslutas med en release i `Release\omrade-<n>\`.

## Områden

Detaljerade uppgifter, fynd-id och historik: [Doc/Tasks](README.md)

| # | Område | Omfattning | Status |
|---|---|---|---|
| 0 | Baslinje | Bygget, alla Checks-grupper och PowerShell-modulen är dokumenterade. Kända flakiga prov: Genre Cleanup steg 3 och djset/mellanslag. I PS 5.1 orsakar BOM i stdin ett problem. | Klart, godkänt av användaren |
| 1 | Kärnbibliotek | `Core\MyLibrary.Core.csproj` innehåller data, sökning, skanning och taggar, frikopplade från UI. | Klart, godkänt av användaren, release `omrade-1` |
| 2 | WPF-skal | Skal med WPF-UI, AvalonDock (mappträd, dockning, auto-dölj, flytande), Fluent.Ribbon, DI/Hosting, tema och fönsterlayout i `settings.json`. Gammal WinForms-Desk hostas under övergången. Spelaren har en egen dockningspanel (tillägg efter iteration 3, beställt av användaren). | Godkänt av användaren, release `omrade-2` |
| 3 | Biblioteksvy och sökning | Listvy, sökning, Avancerad sökning och bakgrundsskanning i WPF. Enligt användarens val B flyttade sökrad, regelrad, statusrad och skanningstjänsten; listan följer med område 4. | Klart efter 2 iterationer, godkänt av användaren |
| 4 | Celleditering och filoperationer | Bibliotekslistan som WPF-DataGrid, redigering av taggar i listan, byte av namn, flytt och radering av filer. | Klart efter 3 iterationer |
| 5 | Egna bibliotek och export | Sparade sökningar/vyer, export och länkreparation (dialogerna SavedViews, Export, LinkRepair och MarkSearch). | Klart efter 2 iterationer, release `omrade-5` |
| 6 | Dubbletter och Genre Cleanup | Dialogerna DuplicateGroup och GenreCleanup i WPF. | Klart efter 3 iterationer, release `omrade-6` |
| 7 | DJ-set och förhandslyssning | DjSetForm, DjSetMatcher, DjPlaylists, PreviewPlayer, WaveformCache och spelaren (BASS). Gemensam spelarkontroll med play/paus, stopp, vågform och spolning ±15 s enligt användarens godkända önskemål 5b, inklusive piltangentspolning och WPF-UI-ikoner (se [Område 7](Omrade-7.md)). | Klart efter 2 iterationer, release `omrade-7` |
| 8 | Avveckling av WinForms | WinForms och Desk tas bort. Kodkarta, handbok och Agents.md uppdateras och en full releasekontroll (`--all`) körs. | Klart efter 2 iterationer, release `omrade-8` |

## Klart-kriterier per område
- Båda granskarna har gett Godkänt.
- De berörda Checks-grupperna är gröna, och `--all` är grön inför release.
- Appen startar på befintlig data och inställningar.
- Gränssnittet är helt mörkt i mörkt tema, och ingen text klipps vid 100–200 % skalning.
- Kodkarta.md och övrig berörd dokumentation är uppdaterad.
- En release ligger i `Release\omrade-<n>\`.

## Kända överföringar till senare områden
- Dialogerna SavedViews, GenreCleanup, LinkRepair, MarkSearch, DuplicateGroup, Export och DjSetForm har fasta pixelmått. I det område som tar över respektive dialog räknas det som ett blockerande fynd.
- De flakiga WinForms-proven (Genre Cleanup steg 3 och djset/mellanslag) ska felsökas enligt systematic-dotnet-debugging i område 6 respektive 7.
- BOM-felet i PS 5.1 för SearchModule.ps1 ska åtgärdas senast i område 8.
