---
name: mylibrary-debug
description: Bygg MyLibrary i Debug för Windows x64 till debug\ och kör bara de Checks-grupper som täcker ändrade och relaterade filer. Behåll bara det senaste bygget.
---

# Debugbygge av MyLibrary

Bygget hamnar i `debug\` och görs bara för Windows x64, framework-dependent med pdb-filer. Mappen töms före varje bygge och innehåller därför bara det senaste bygget. Den ignoreras av git.

## Steg

1. Kör från projektroten:
   ```powershell
   pwsh -NoProfile -File .agents/skills/mylibrary-debug/debug.ps1
   ```
   Utan parametrar läses ändrade filer från `git status`. För flera filer, anropa skriptet direkt i PowerShell 7 med `& ./.agents/skills/mylibrary-debug/debug.ps1 -ListOnly -Files src/Core/Data/Move.cs,src/Shell/Tracks/LibraryList.xaml`. Med `-ListOnly` visas bara de valda grupperna.
2. [debug.ps1](debug.ps1) mappar varje ändrad fil under `src\` mot Checks-grupper och kör dem tillsammans efter bygget. Om PowerShell-modulen, `SearchApi`, `Engine` eller `SearchModule.ps1` ändrats körs även `SearchModule.ps1` mot `debug\PowerShell\MyLibrary.psd1` i PowerShell 7.
3. Om skriptet varnar för en fil utan grupp, välj grupper själv enligt tabellen i [testskillen](../mylibrary-test/SKILL.md) och kör dem med `dotnet run --project src/Checks/Checks.csproj -- <grupper>`.

Markdownfiler och filer utanför `src\` ger inga tester. Kontrollera dem mot källkoden och länkarna. Hela sviten körs bara vid release, se [mylibrary-release](../mylibrary-release/SKILL.md).

Första matchande mönster i [debug.ps1](debug.ps1) gäller. Kontrollera med `-ListOnly` vid nya filer. Jämför med [testskillen](../mylibrary-test/SKILL.md) även om inga varningar visas.
