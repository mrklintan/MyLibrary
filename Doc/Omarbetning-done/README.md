# Uppgifter för WPF-omskrivningen

Planeraren äger de här filerna. Översikt och låsta beslut finns i [Omskrivningsplan](Omskrivningsplan.md), och arbetsflödet beskrivs i `.agents/skills/mylibrary-agentflode/SKILL.md`.

Det finns 9 områden, numrerade 0–8. Område 0–2 är klara och område 3–8 beskrivs i separata filer:

| Fil | Område |
|---|---|
| [Omrade-3.md](Omrade-3.md) | Biblioteksvy och sökning |
| [Omrade-4.md](Omrade-4.md) | Celleditering och filoperationer |
| [Omrade-5.md](Omrade-5.md) | Egna bibliotek, sparade sökningar, export och länkreparation |
| [Omrade-6.md](Omrade-6.md) | Dubbletter och Genre Cleanup |
| [Omrade-7.md](Omrade-7.md) | DJ-set och förhandslyssning |
| [Omrade-8.md](Omrade-8.md) | Avveckling av WinForms och slutlig release |

## Fynd-id

Granskarna numrerar fynden **per område och per granskare**:

- **B** betyder blockerande. Ett B-fynd stoppar Godkänt.
- **F** betyder Bör. Fyndet ska normalt åtgärdas i området.
- **K** betyder Kan. Fyndet är valfritt och kan flyttas till ett senare område.

Ett id behåller samma nummer genom alla iterationer i ett område. Samma id kan därför betyda olika saker i olika områden och hos olika granskare. Ange alltid fynden som `Område <n> Kod|UX <id>`, till exempel *Område 2 Kod F4*.

## Gemensamma klart-kriterier för område 3–8

- Båda granskarna har gett Godkänt, och berörda Checks-grupper är gröna. Före release ska även `--all` och `SearchModule.ps1` vara gröna i PowerShell 5.1 och 7.
- Området är skrivet i WPF med en ViewModel (CommunityToolkit.Mvvm) och en modulregistrering `AddXxxModule()`. Logiken ligger i Core eller i en tjänst, inte i code-behind.
- Inga hårdkodade färger, bara DynamicResource. Gränssnittet ska vara helt mörkt i mörkt tema och fungera i ljust tema.
- Inga fasta pixelmått och ingen utskuren text vid 100, 150 och 200 % skalning eller när fönstret ändrar storlek. Testa med appens eget fönster, inte med globala tangenttryck eller helskärmsbilder.
- UI-mönster ska följa Fluent/WPF-UI eller ett etablerat bibliotek, inte egna kontroller.
- Gammal WinForms-kod för området tas bort från `Desk`, och `LegacyWorkspace` krymper i takt med det.
- Svenska texter och KeyTips ska vara unika inom fliken.
- Kodkarta.md och Anvandarhandbok.md är uppdaterade, och statusen i Omskrivningsplan.md är satt.
- Releasen ligger i `Release\omrade-<n>\` och startar på befintlig data i `%LOCALAPPDATA%\MyLibrary`.

## Historik: område 2 (WPF-skal), klart efter 3 iterationer

Blockerande fynd per iteration: 5 → 0 → 0. Alla fynd nedan är åtgärdade om inget annat anges.

| Id | Problem | Åtgärd |
|---|---|---|
| Område 1 Kod F1 | För bred `InternalsVisibleTo` i Core | Endast de ingångar appen använder exponeras |
| Kod B1 | Gammal dockning och RibbonStrip låg kvar i Desk | Ersatta av AvalonDock och Fluent.Ribbon |
| Kod B2 | Testerna körde inte Desk som i skalet | `WpfShellChecks` kör det nya skalet |
| Kod B3 | Fasta mått klippte text vid 150–200 % | DIP-layout och kontrollen `WpfDpiChecks` |
| Kod F1–F3 | Inställningsladdningen var utspridd, enheterna var oklara och en trasig panellayout saknade reserv | Samlad laddning, enheter dokumenterade och reserv till standardlayouten |
| Kod F4 | Regelinmatningen låg i dolda WinForms-kontroller | Ersatt av `RuleInput` |
| Kod K2 | Kolumnbredder sparades i fysiska pixlar | Sparas nu i DIP med engångsmigrering via `ColumnsInDip` |
| UX F1 | Engelska texter i ribbon | `SwedishRibbonLocalization` |
| UX F2 | Temaknappen visade fel ikon | Rättad |
| UX F3 | Alt+V+T verkade inte fungera | Felet låg i testets tangentsändning, inte i appen |
| UX F4 | KeyTips hade fel placering och färg | Rättade |
| UX F5 | Ljust tema i Avancerad sökning saknade resurser | Rättat |
| UX K4 | KeyTip D fanns två gånger | F används för Frigör/Docka mappar |

Beslut i område 2:
- Ljust tema är standard för nya användare.
- Temaväxlingen ligger i Visa-fliken.
- Appen startas alltid med `--data-directory` vid test.
- Agenterna skickar inga globala tangenttryck. Bakgrunden var en incident där tangenttryck och en skärmbild hamnade i användarens Teams-möte.

## Historik: område 8 (avveckling av WinForms), klart efter 2 iterationer

Blockerande fynd per iteration: 1 → 0. Kod B1: Mermaid-noden `Desk` i kodkartan döptes om till `Workspace`. WinForms, `UI/` och Desk är borttagna, appen och Checks har app.manifest med PerMonitorV2, och releasekontrollen gick igenom.

## Överförda fynd och kända problem

| Fynd | Hanteras i |
|---|---|
| Område 2 Kod K3: fasta pixelmått i dialogerna SavedViews, MarkSearch, Export och LinkRepair. Blockerande när dialogen tas över. | 5 |
| Område 2 Kod K3: fasta pixelmått i DuplicateGroup och GenreCleanup | 6, åtgärdat |
| Område 2 Kod K3: fasta pixelmått i DjSetForm | 7, åtgärdat (ersatt av WPF-fönstret DjSetWindow) |
| Område 2 Kod K5: DjSetForm kopierar kolumnbredder innan migreringen `ColumnsInDip` har körts | 7, åtgärdat (DjSetForm borttagen) |
| Flakigt WinForms-prov: Genre Cleanup steg 3 | 6, åtgärdat (WPF-fönstret väntar på verktygets egen `Task`) |
| Flakigt WinForms-prov: djset/mellanslag | 7, åtgärdat (provet skrivet om för WPF) |
| Område 7 användarbeslut: ska ←/→ spola även i huvudlistan (i dag ja, enligt 5b punkt 4), och är spelarens WPF-UI-ikoner rätt val? | Användaren |
| Område 5 UX K2: förloppsdialogen för export saknar Avbryt (LibraryExport stöder inte avbrott) | Valfritt |
| Område 5 UX K5: valideringstexten i Sök dubletter står kvar när valet är giltigt | Valfritt |
| BOM-fel i Windows PowerShell 5.1 när stdin innehåller UTF-8-BOM (`0xEF`) i `SearchModule.ps1` | 8, åtgärdat |
| Område 3/8 Kod K2: `ScanService` skapas i `LibraryWorkspace` och registreras inte i `WorkspaceModule` | Valfritt |
| Område 8 UX K1: markerad text i cellredigeraren använder systemets blå i stället för accentfärgen | Valfritt |

## Ej verifierat i miljön

Fysisk bland-DPI, ändrad Windows-skalning, RDP och visuell kontroll av KeyTips kunde inte verifieras, eftersom båda skärmarna kör 96 DPI. Användaren kontrollerar detta manuellt vid varje release.
