# MyLibrary – kodkarta

**Läs först raden för din uppgift och följ sedan symbolerna i filregistret.** Kartan täcker projektets egen C#-kod, PowerShell-kod, projektfiler och kontroller. Genererade och publicerade kopior representeras av sina källor. Kartan är vanlig Markdown med ett Mermaid-diagram som GitHub kan rendera.

## Hitta rätt startpunkt

| Uppgift eller symptom | Läs i denna ordning |
|---|---|
| En sökning missar en artist eller ger olika träffar i GUI och PowerShell | `Engine.Normalize / Compile` → `Library.BuildQuery` → `Desk.LoadRows` respektive `SearchApi.Run`. Verifiera med `Checks/SearchModule.ps1`. |
| Listan hoppar eller urvalet försvinner vid skanning | `Scanner.Run` (commit per mapp) → `Desk.StartScan` → `ScanCommitted` → `LoadRows(incremental)` → `ApplyScanRows`. Kontrollera testet för oförändrad bakgrundsskanning. |
| Långklick, F2, Tab eller Ctrl+C går till fel cell | `Desk.InstallMenus` → `LibraryGrid.ProcessCmdKey` eller `CellInputBox.ProcessCmdKey` → `OpenCellEditor / NextCell` → `RestoreEditedCell`. |
| Genrestädning eller ID3 från PowerShell ger fel värde | `Desk.OpenGenreCleanup` → `GenreSources / CheckGenreFiles` (riktad omläsning via `Scanner.IndexFile`) → `PreviewGenres / PreviewGenreUndo` → `WriteGenreChange` → `SetIndexedTag / ReplaceTagFile`. PowerShell går via `Set-MyLibraryTag` → `SearchApi.Run (SetTag)` → samma taggskrivning. |
| Ett sparat värde, filnamn eller flyttmål blir fel | `Desk.ApplyCellChange` → `Library.EditCell` → `ReplaceTagFile`, `Rename` eller `MoveToFolder`. Följ omvänd väg via `UndoCell`. |
| En flyttad fil försvinner för tidigt från vyn | `MoveToFolder` avgör medlemskap i indexet. `Desk.movedRows`, `IncludeMovedRows` och `ReloadFolderView` styr hur länge raden syns. |
| Ett menykommando, en undermeny eller en dialog har fel färg | Börja i `AppTheme` för paletten. Följ `Desk.Theme` → `ApplyMenuTheme` → `AppTheme.ApplyMenu` för menyer, inklusive **Exportera**. Dialoger går via `ShowThemedDialog` → `AppTheme.Apply`. Testgruppen `main` öppnar exportmenyn i båda teman. |
| Inställning eller layout återställs fel | `Settings.Load / Save` → uppstart och stängning i `Desk`. |
| QuickPlay startar fel instans eller mapp | Börja i `Desk.OpenInQuickPlay`. Följ därefter gränsen till spelarens eget projekt längst ned. |
| En export saknar låtar eller två filer har samma namn | `Desk.AddExportMenu` → `ExportLibrary` → `LibraryExport.Run`. Egna bibliotek skickar `collection`, sparade resultat skickar `viewId`. Kontrollera namnkrockar med gruppen `export`. |
| En virtuell fillänk behöver repareras | `InstallLinkRecovery` sparar taggar vid bortfall. Följ `MissingLinks` → `Desk.OpenLinkRepair` → `RepairCandidates` → `RepairLink`. |
| Fel källa i dublettguiden eller Genre Cleanup | `Desk.AddSourceCommands` → `SourcePicker` → `ToolSource.Query` → `Library.BuildQuery`. Samma urval används av `SaveDuplicates`, `GenreTracks` och `PreviewGenreUndo`. |
| En virtuell gren går inte att flytta | `Desk.InstallCollectionDrag` → `Library.MoveCollection` → `Desk.BuildTree`. Vanliga sökningar och manuella bibliotek använder samma noder. För dublettresultat sparar `MoveView` placeringen i `view_placement`. |

## Systemet i en bild

```mermaid
flowchart TD
    Entry["Program.Main"] -->|Windows| Desk["Desk · WinForms"]
    PS["PowerShell-modul"] -->|"dotnet MyLibrary.dll --search-api"| API["SearchApi.Run"]
    Entry -->|sökläge| API
    Desk -->|läs vy| Query["Library.BuildQuery / Query"]
    API -->|bygg eller sök| Query
    Query -->|kompilera regler| Engine["Engine"]
    Query -->|SELECT| DB[("SQLite")]
    Desk -->|starta skanning| Scan["Scanner.Run / IndexFile"]
    Files["MP3 / AIF / WAV"] -->|ID3 för MP3/AIF, ljuddata för WAV| Scan
    Scan -->|transaktion per mapp| DB
    Scan -->|ändrade sökvägar efter commit| Delta["Desk.ScanCommitted / ApplyScanRows"]
    Delta -->|uppdatera bundna rader| Desk
    Desk -->|spara eller ångra cell| Edit["Library.EditCell / UndoCell"]
    Edit -->|tagg, namn eller sökväg| Files
    Edit -->|håll indexet aktuellt| DB
    Desk -->|läs och spara layout| Settings["settings.json"]
    Desk -->|mapp via pipe eller processstart| QP["QuickPlay · separat program"]
    Desk --> Export["LibraryExport.Run"]
    Export --> Query
    Export --> Output["M3U / CSV / kopierade musikfiler"]
```

## Filregister

| Källa | Ansvar och symboler att söka efter |
|---|---|
| [MyLibrary.csproj](../MyLibrary.csproj) | Windows-programmets målramverk, WinForms, TagLibSharp, Microsoft.Data.Sqlite och kopiering av PowerShell-modulen. Exkluderar tester och publiceringskatalog från huvudprojektet. |
| [App/Program.cs](../App/Program.cs) | `Main` väljer GUI eller `--search-api`. GUI öppnar användarens datakatalog, initierar databasen och startar `Desk`. |
| [App/Settings.cs](../App/Settings.cs) | `Settings` och `ColumnState` äger JSON-format, standardvärden och sparande via temporär fil. |
| [App/SearchApi.cs](../App/SearchApi.cs) | `Run` läser en JSON-begäran från stdin, validerar regler och lägger till enkel sökning. `Roots` listar registrerade sökvägar och visningsnamn. `ResolveLibrary` löser biblioteksval för Build och Find. `Build` returnerar SQL och parametrar. `Find` skriver ett JSON-objekt per träff. Fel går till stderr med felkod. |
| [Search/Engine.cs](../Search/Engine.cs) | `Rule`, `Fields`, `Words`, `Normalize`, `Compile`, `Preview`. Översätter visningsnamn till tillåtna fält och bygger vänstergrupperade villkor med parametrar. |
| [Data/Library.cs](../Data/Library.cs) | `RemoveRoot` avregistrerar en rot och rensar rader som saknar annan rot i en transaktion. `Init` skapar schema. `Open` registrerar SQLite-funktionerna `norm`, `words` och `phrase`. `BuildQuery` lägger till mappfilter, sökvillkor och valfri mängd ändrade sökvägar. `Query` returnerar en `DataTable`. |
| [Data/Collections.cs](../Data/Collections.cs) | Egna biblioteksrötter, mapphierarki och fillänkar. Transaktioner skyddar gruppändringar och kontrollerar namn, mål och cykler. |
| [Data/SearchLibraries.cs](../Data/SearchLibraries.cs) | `SaveSearchLibrary` och `MigrateSearchLibraries` sparar sökträffar som virtuella mappar och fillänkar. `CreateSearchTree` grupperar dem efter närmaste registrerade biblioteksrot och källkatalog. |
| [UI/Desk.Collections.cs](../UI/Desk.Collections.cs) | Bygger egna trädgrenar, menyer och dra-och-släpp för låtar och mappar. Egna noder har negativt vy-id i trädnyckeln. |
| [Data/SavedViews.cs](../Data/SavedViews.cs) | Validerar dublettfält, grupperar med SQLite-fönsterfunktioner och sparar träffar i `saved_views` och `saved_members`. Namnbyte påverkar endast vyn. |
| [Search/DuplicateQuality.cs](../Search/DuplicateQuality.cs) | Jämför format och kontrollerar PCM och ID3 för AIF vid kvalitetsval i dublettgrupper. |
| [UI/Desk.MarkSearch.cs](../UI/Desk.MarkSearch.cs) | Modal sökning för tillägg och borttagning av markeringar, med förhandsgranskning. |
| [UI/DuplicateMarks.cs](../UI/DuplicateMarks.cs) | Håller markerade sökvägar och ångrar ett ändringssteg. Matchar vanlig text och reguljära uttryck. |
| [UI/MediaColumns.cs](../UI/MediaColumns.cs) | Gemensam formatering av storlek och längd, numerisk sortering i dublettlistan och högerklick på dess kolumnrubrik. |
| [UI/RecycleProgress.cs](../UI/RecycleProgress.cs) | Modal förloppsdialog för papperskorgen. Flytten körs på en separat STA-tråd och räknas efter databasens commit. |
| [UI/Desk.DuplicateGroup.cs](../UI/Desk.DuplicateGroup.cs) | Visar alla grupper i ett sparat dublettresultat, visar sökväg och filuppgifter samt hanterar lyssning och bekräftad städning. |
| [App/ShellFile.cs](../App/ShellFile.cs) | Bevarar filnamnet i långa sökvägar för skalöppning och markerar filen i Utforskaren via dess skalidentifierare. |
| [App/RecycleBin.cs](../App/RecycleBin.cs) | Använder Windows IFileOperation för att skicka en vald fil till papperskorgen. |
| [UI/Desk.SavedViews.cs](../UI/Desk.SavedViews.cs) | Dublettguide, spara avancerad sökning, virtuell rot och mappurval. `RenameRootLabel` sparar visningsnamnet i inställningarna. `SaveResult` kör lagringen i bakgrunden och visar status tills alla pågående sparningar är klara. `CurrentQuery` bygger samma urval för listan och för Spara. |
| [Scanning/Scanner.cs](../Scanning/Scanner.cs) | `Supported`, `Run`, `IndexFile`, `TagFields`. Prioriterar vald mapp, jämför ändringstid och storlek, indexerar taggar, rensar försvunna filer och rapporterar bekräftade ändringar. |
| [Data/GenreCleanup.cs](../Data/GenreCleanup.cs) | Räknar genrer, föreslår större mål och bygger förhandsvisningen. Ångerposten i `genre_history` skrivs eller tas bort i samma transaktion som låtens indexuppdatering. |
| [UI/Desk.GenreCleanup.cs](../UI/Desk.GenreCleanup.cs) | Maximerad dialog med citatvisning per genre för urval och förhandsvisning, massändring, framsteg, avbrott och flerstegsångring. `FilterSources` filtrerar källistan på del av genrenamnet vid inmatning och efter omläsning. Dubbelklick förhandsgranskar i källistan. Enter väljer Verkställ om knappen är aktiv, annars Förhandsgranska. Pil upp/ned nollställer förhandsvisningen. |
| [Data/CellEdit.cs](../Data/CellEdit.cs) | `FileVersion`, `CellChange`, `EditCell`, `UndoCell`, `ReplaceTagFile`, `ReadCell`, `WriteCell`. Förbereder och läser tillbaka en ändrad taggfil före ersättning. Kopia och versionskontroller stöder ångring. Skannern återanvänder taggläsningen. |
| [Data/LinkRepair.cs](../Data/LinkRepair.cs) | Sparar senaste taggar vid bortfall, återansluter återfunna sökvägar och verifierar ersättningsval i en transaktion. |
| [UI/Desk.LinkRepair.cs](../UI/Desk.LinkRepair.cs) | Val av död länk, fysiskt bibliotek och fält. Förhandsgranskning och markering av ersättare. |
| [UI/Desk.Export.cs](../UI/Desk.Export.cs) → [App/LibraryExport.cs](../App/LibraryExport.cs) | Exportmeny och destinationsval för egna bibliotek och sparade resultat. Exporten hämtar urvalet med BuildQuery och skriver M3U, CSV eller kopior till en platt mapp. |
| [Data/Rename.cs](../Data/Rename.cs) | `Rename` validerar namnet och samordnar namnbyte med SQLite. `Rebase` räknar om sökvägar till rötter, mappar och filer vid mappnamnbyte. |
| [Data/Move.cs](../Data/Move.cs) | `MoveToFolder` behåller filnamnet och kräver en befintlig destinationsmapp. `ContainsFolder` avgör om filen ska indexeras där. Använder `Scanner.IndexFile` när en flytt in i biblioteket kräver en ny rad. |
| [UI/Desk.cs](../UI/Desk.cs) | Huvudfönstrets sammansättning och livscykel, söksteg, mappträd via `BuildTree`, `LoadRows`, `StartScan`, kolumnåterställning, automatisk döljning via `SetAutoHide / RevealFolders`, flytande fönster via `ToggleDock` och övergripande `Theme`. |
| [UI/Desk.BackgroundScan.cs](../UI/Desk.BackgroundScan.cs) | `InstallBackgroundScan` kopplar inställningen till mappvalet. `QueueSelectedFolder` prioriterar en fysisk mapp i en minneskö med högst tio baksteg. `LoadRows` binder cacheträffarna innan `StartScan` tar nästa jobb. `ScanCommitted` samlar sökvägar. `ApplyScanRows` ändrar, inför eller tar bort träffar i befintlig tabell med sökvägen som nyckel. |
| [UI/Desk.CellEditor.cs](../UI/Desk.CellEditor.cs) | `InstallCellEditor`, `OpenCellEditor`, `ListCommand`, `NextCell`, `ApplyCellChange`, `RestoreEditedCell`. Äger långklick, tangentfokus, flyttade rader och den senaste ångermöjligheten. |
| [UI/Desk.Commands.cs](../UI/Desk.Commands.cs) | `InstallMenus`, `CopyFiles`, `OpenFile`, `OpenInQuickPlay`, `ShowColumns`, `RenameItem`. Här finns Windows skalöppning, Utforskaren och Urklippsformatet för filer. |
| [UI/AppTheme.cs](../UI/AppTheme.cs) | Gemensam palett. `SetWindowsMode` ställer in WinForms färgläge vid start och temabyte. `Apply` färgsätter alla kontrollträd och tabeller, `ApplyNative` tematiserar Windows-kontroller vid skapande av fönsterhandtag. `ApplyMenu` använder samma renderare på varje menynivå för text, markering, pilar, bockar och ikoner. |
| [UI/Desk.Theme.cs](../UI/Desk.Theme.cs) | Väljer aktuell palett. `ConfigureRibbon` ritar träd och kombinationsrutor, `ApplyMenuTheme` uppdaterar menyer och Windows-kontroller och `ShowThemedDialog` applicerar paletten före visning. |
| [UI/RibbonStrip.cs](../UI/RibbonStrip.cs) | `RibbonStrip.AddPage` och `SelectedIndex` styr flikarnas knappar, innehåll och markering. |
| [UI/ThemedComboBox.cs](../UI/ThemedComboBox.cs) | `ThemedComboBox.WndProc` ritar kombinationsrutans pil i mörkt tema. |
| [PowerShell/MyLibrary.psd1](../PowerShell/MyLibrary.psd1) | Modulmanifest med lägsta PowerShell-version, modulversion och exporterade funktionsnamn. |
| [PowerShell/MyLibrary.psm1](../PowerShell/MyLibrary.psm1) | `Get-MyLibraryRoot`, `New-MyLibraryRule`, `New-MyLibraryQuery` och `Find-MyLibraryTrack`. Den interna `Invoke-LibrarySearch` hittar DLL-filen och förmedlar UTF-8/JSON till sökprocessen. |
| [Snippets/Import-ScreenshotTracks.ps1](../Snippets/Import-ScreenshotTracks.ps1) | Läser JSON med artist, titel och mix. Söker via den publicerade modulen och länkar bekräftade inspelningar i valt eget bibliotek. |
| [Checks/Checks.csproj](../Checks/Checks.csproj) | Körbart Windows-testprojekt med projektreferens till MyLibrary. |
| [Checks/Program.cs](../Checks/Program.cs) | Valbara testgrupper och explicit `--all` för release. Integrationskontroller med temporära MP3/AIF/WAV-filer, SQLite och WinForms. Täcker bland annat skanning, sökning, filoperationer, ångring, inkrementella raduppdateringar och tangentsekvenser. |
| [Checks/SearchModule.ps1](../Checks/SearchModule.ps1) | Bygger ett litet testindex med Python och anropar den publicerade PowerShell-modulen eller manifestet som anges med `-ModulePath`. Kontrollerar bland annat regelkombinationer, SQL-parametrar, mappurval och tomma träfflistor. |

**Key och Energi.** `Library.Init` utökar äldre index med `musical_key` och `energy`. NULL markerar rader som behöver läsas om vid nästa skanning. `ReadCell / WriteCell` hanterar TKEY och den beskrivna TXXX-ramen EnergyLevel. `Library.BuildQuery` exponerar dem i GUI och PowerShell.

## Var tillståndet finns

| Plats | Innehåll och livslängd |
|---|---|
| Musikfilen | Själva ID3-taggarna. Externa ändringar kan upptäckas vid nästa skanning. |
| `%LOCALAPPDATA%\MyLibrary\library.sqlite` | `collection_nodes` och `collection_links` lagrar egna mappar och referenser till låtar. `missing_tracks` bevarar taggar för döda länkar. `saved_views` och `saved_members` lagrar sparade sökningar och dublettresultat. `roots` innehåller tillagda biblioteksmappar, `folders` relationen mellan mapp och förälder och `songs` en rad per sökväg med taggar, filstorlek, ändringstid, läsfel och `common`. Det sistnämnda är den normaliserade kombinationen av filnamn, artist, titel och album. SQLite använder WAL. |
| `%LOCALAPPDATA%\MyLibrary\settings.json` | Vald sökväg, biblioteksrötternas visningsnamn (`RootNames`), panelens nålläge (`AutoHideFolders`), söksteg, tema, skanningsval, kolumner och fönsterlayout över programstarter. |
| `Desk` under körning | `revision` förhindrar att ett äldre söksvar skriver över en nyare vy. `pendingPaths` samlar skanningsändringar. `folderGeneration` avgränsar vyn för bland annat flyttade rader. `lastChange` håller den senaste celländringen för ångring. |

## Gränsen mot QuickPlay

`OpenInQuickPlay` skickar den fullständiga sökvägen till en mapp eller en M3U-fil via en namngiven pipe för aktuell Windows-användare och session. Om anslutningen får timeout startar MyLibrary `QuickPlay\QuickPlay.WinUI.exe` relativt den körande appen med sökvägen som ett argument. Efter en lyckad M3U-export anropar `Desk.ExportLibrary` → `ShowExportResult` → `OpenInQuickPlay` när användaren väljer **Ja**.

På denna arbetsstation finns källprojektet i `C:\Git\QuickPlay`. Under dess `src/QuickPlay.WinUI/` hanterar `App.xaml.cs` instansvalet, `FolderActivation.cs` vidarebefordran och mottagning, `MainWindow.xaml.cs` öppnandet av mappen och `WindowPlacement.cs` fönsterstorlek och maximering. Vid ändringar över projektgränsen ska den kompatibla spelaren publiceras till MyLibrarys `Release\QuickPlay` för att följa med appen.

**Samtidig skanning och städning.** Skannern läser filernas taggar före skrivtransaktionen. Om en annan anslutning har ändrat indexet under läsningen (`PRAGMA data_version`) tar skannern om mappen.

**Skanningsomfång.** Automatiska jobb börjar i vald fysisk undermapp. F5 kan också välja en registrerad rot. Manuell biblioteksskanning använder alla rötter. `ScanCheckpoint` håller omfång, undermappsval och återstående arbete vid prioriteringsbyte.

**Paus och återupptagning.** `Desk.HandleScanCommand` sparar `ScanPaused` och avbryter arbetaren. `Scanner.Run` rullar tillbaka aktuell mapp och lämnar väntande och besökta kataloger till `SaveInterruptedPass`. Kön lagras bredvid inställningarna i `settings.json.scan`. Bekräftad borttagning av rot inväntar arbetaren och rensar kön före `RemoveRoot`.

## Underhåll kartan

Filregistret beskriver handskrivna källor. Kör följande från projektroten för att jämföra kartan med det aktuella filträdet efter en ändring.

```powershell
rg --files -g '*.cs' -g '*.csproj' -g '*.ps1' -g '*.psm1' -g '*.psd1' -g '!**/bin/**' -g '!**/obj/**' -g '!Release/**'
```

Den förenklade kartan använder namngivna relationer och direkta källhänvisningar för att göra projektet navigerbart. Förebild för upplägget är [Graphify](https://github.com/Graphify-Labs/graphify).
