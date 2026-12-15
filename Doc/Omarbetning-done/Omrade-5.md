# Område 5 – Egna bibliotek, sparade sökningar, export och länkreparation

Status: Klart efter 2 iterationer. Lokal release: `Release\omrade-5\`. Gemensamma klart-kriterier finns i [README](README.md). Bygger på område 3 och 4.

## Mål
Allt som rör virtuella samlingar flyttas till WPF: egna biblioteksmappar, sparade sökningar och vyer, markeringssökning, export och länkreparation.

## Omfattning
- **Egna bibliotek** (`UI/Desk.Collections.cs`, `Core/Data/Collections.cs` och `SearchLibraries.cs`). De visas som ett träd i en AvalonDock-panel eller i navigationsfältet. Funktioner: skapa, byta namn, ta bort, dra och släppa till släppmål, fillänkar och mappflytt.
- **Sparade sökningar och vyer** (`UI/Desk.SavedViews.cs` och `Core/Data/SavedViews.cs`):
  - Fältval och lagring av virtuella sökningar och dublettgrupper.
  - WPF-dialog eller panel utan fasta pixelmått (Område 2 Kod K3).
- **Markeringssökning** (`UI/Desk.MarkSearch.cs`) som WPF-dialog (Område 2 Kod K3).
- **Export** (`UI/Desk.Export.cs` och `Core/App/LibraryExport.cs`):
  - Format: M3U, CSV och platt kopiering.
  - Exporten hämtar hela den valda nodens innehåll via `LibraryExport.Run`.
  - Vid platt kopiering bevaras olika källfiler med identiska namn.
  - WPF-dialog (Område 2 Kod K3).
- **Länkreparation** (`UI/Desk.LinkRepair.cs` och `Core/Data/LinkRepair.cs`) som WPF-dialog (Område 2 Kod K3).

## Bevara
- Befintliga egna bibliotek och sparade sökningar i `library.sqlite` ska laddas oförändrade.
- Exportformaten ska vara oförändrade.

## Tester
- Checks-grupperna `collections`, `views`, `export`, `search` och `main`.
- Exporttestet körs med två vanliga källmappar och identiska filnamn.

## Risker
- Dra och släpp mellan WPF-listan och trädet måste fungera samtidigt med AvalonDock.
- Gamla sparade vyer kan referera fältnamn. Kontrollera bakåtkompatibiliteten.
