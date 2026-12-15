# Område 4 – Celleditering och filoperationer

Status: Klart efter 3 iterationer; båda granskarna godkände iteration 3. K2/K3 åtgärdade därefter med WPF-UI-resurser (synligt radhuvud, ControlAltFillColorQuarternary). Gemensamma klart-kriterier finns i [README](README.md). Bygger på område 3.

## Mål
Listan blir en WPF-DataGrid, och taggredigering i listan samt namnbyte, flytt och radering till papperskorgen flyttas till WPF med samma säkerhet som i dag. Användarens beslut (alternativ B): listvyn flyttades hit från område 3 så att appen alltid har exakt en lista.

## Omfattning
- **Listvy.** En virtualiserad WPF-DataGrid som centralt dokument i AvalonDock:
  - Kolumnerna kommer från `UI/MediaColumns.cs`. Kolumnval, ordning och bredder fungerar, med bredder i DIP (`ColumnsInDip`).
  - Sortering, markering och flera markerade rader fungerar.
  - Kvalitetsmarkeringar, DJ-märken (`DjBadges`) och döda länkar visas som i dag.
  - Visning i Utforskaren och skalöppning (`App/ShellFile.cs`, gruppen `shell`).
  - Bakgrundsskanningen får inte nollställa markering eller rullning.
  - Mät laddning och rullning med ett stort bibliotek. Uppmätt i `main` (`CheckListScale`) med 50 000 rader: bindning och layout cirka 0,4 s, rullning till slutet och tillbaka cirka 0,1 s, och bara en skärmfull rader skapas.
- **Celleditering** (`UI/Desk.CellEditor.cs` och `Core/Data/CellEdit.cs`):
  - Redigering i WPF-DataGrid av MP3 och AIF. WAV saknar redigerbara taggar.
  - Flervärden använder exakt ` / `.
  - Tangenterna i listan och i textredigeraren har olika betydelse. Tab går till nästa synliga redigerbara kolumn i `DisplayIndex`-ordning.
  - En åtgärd knyts till filens sökväg och fältnamn, inte till radindex.
  - Ångra gäller den senaste celländringen.
- **Namnbyte och flytt** (`Core/Data/Rename.cs` och `Move.cs`):
  - Fil och SQLite samordnas även vid fel.
  - Filkrockar hanteras som i dag.
  - En flyttad rad får ligga kvar i aktuell vy.
- **Radering till papperskorgen** (`App/RecycleBin.cs` och `UI/RecycleProgress.cs`). Förloppet visas i en WPF-dialog enligt Fluent-mönster.
- **Kommandon** (`UI/Desk.Commands.cs`). Kontextmenyer, ribbonknappar och kortkommandon för dessa åtgärder blir `RelayCommand` i ViewModel. Listans meny och genvägar går via `LibraryListViewModel`, som anropar Desks befintliga logik genom `ILibraryListActions`. Trädets menyer är fortfarande WinForms och flyttas när Desk avvecklas.
- Indexstädning efter diskändringar.

## Utanför omfattningen
Genre Cleanup (område 6) och dubblettgranskningens papperskorgsflöde (6). De använder dock samma papperskorgstjänst.

## Bevara
- Taggredigering, namnbyte och flytt har olika kodvägar. Slå inte ihop dem.
- Ångringen ska fortsätta fungera, och ingen användarfil får skrivas om oavsiktligt.

## Tester
- Checks-grupperna `tags`, `files`, `main`, `media` (samtidig skanning och flytt, modal förloppsdialog) och `shell`, samt WPF-kontroller för listan vid 100, 150 och 200 %.
- Lägg till karaktäriseringstester enligt csharp-regression-safety innan WinForms-vägen tas bort.

## Risker
- Kantfallen kring Tab och Enter/Esc i WPF-DataGrid skiljer sig från WinForms. Testa tangentflödet explicit med UI Automation mot appens process.
- En skanning som pågår samtidigt som en flytt får inte ge dubbla rader.
