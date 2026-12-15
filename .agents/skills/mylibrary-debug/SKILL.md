---
name: mylibrary-debug
description: Bygg MyLibrary i Debug för Windows x64 till debug\ och kör bara de Checks-grupper som täcker ändrade och relaterade filer. Behåll bara det senaste bygget.
---

# Debugbygge av MyLibrary

Bygget hamnar i `C:\Git\MyLibrary\debug` och görs bara för Windows x64, framework-dependent med pdb-filer. Mappen töms före varje bygge och innehåller därför bara det senaste bygget. Den ignoreras av git.

## Steg

1. Kör från projektroten:
   ```powershell
   pwsh -NoProfile -File .agents/skills/mylibrary-debug/debug.ps1
   ```
   Utan parametrar läses ändrade filer från `git status`. Ange egna filer med `-Files src/Core/Data/Move.cs,src/Shell/Tracks/LibraryList.xaml`. Med `-ListOnly` visas bara de valda grupperna.
2. [debug.ps1](debug.ps1) mappar varje ändrad fil under `src\` mot Checks-grupper och kör dem tillsammans efter bygget. Om PowerShell-modulen, `SearchApi`, `Engine` eller `SearchModule.ps1` ändrats körs även `SearchModule.ps1` mot `debug\PowerShell\MyLibrary.psd1` i PowerShell 7.
3. Om skriptet varnar för en fil utan grupp, välj grupper själv enligt tabellen i [Agents.md](../../../Agents.md) och kör dem med `dotnet run --project src/Checks/Checks.csproj -- <grupper>`.

Markdownfiler och filer utanför `src\` ger inga tester. Kontrollera dem mot källkoden och länkarna. Hela sviten körs bara vid release, se [mylibrary-release](../mylibrary-release/SKILL.md).

## Mappning

Första matchande mönster i skriptet gäller. Uppdatera tabellen i skriptet när källfiler eller grupper tillkommer.

| Ändrade filer | Grupper |
|---|---|
| `App/ShellFile` | shell |
| `App/RecycleBin`, `RecycleProgress` | duplicates |
| `SearchApi`, `src/PowerShell/`, `SearchModule.ps1` | search + modulkontroll |
| `LibraryExport`, `*.Export.cs` | export |
| `CellEdit`, `*.CellEditor.cs` | tags main |
| `Data/Move`, `Data/Rename` | files |
| `Collections`, `SearchLibraries`, `LibraryScope`, `LinkRepair` | collections |
| `SavedViews`, `MarkSearch` | views |
| `WpfToolChecks` | duplicates genres main |
| `GenreCleanup` | genres |
| `Duplicate*` | duplicates media |
| `DjSet`, `DjPlaylists`, `DjBadges` | djset |
| `Search/Engine` | search views + modulkontroll |
| `ScanService`, `*.BackgroundScan.cs` | main navigation pause |
| Övriga `Core/Scanning/` | media index pause |
| `Data/Library`, `Data/ILibrary` | index search |
| `Core/Audio/` | djset main |
| `MediaColumns` | media main |
| `Shell/Navigation/` | navigation |
| `WpfDialogChecks` | views export collections |
| `CoreChecks` | search index |
| Övriga `Shell/`, `App/Program`, `Settings`, `Checks/Wpf*` | main |
