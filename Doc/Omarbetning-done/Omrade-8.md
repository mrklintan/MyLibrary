# Område 8 – Avveckling av WinForms och slutlig release

Status: Klart efter 2 iterationer, release `omrade-8`. Gemensamma klart-kriterier finns i [README](README.md). Bygger på område 3–7.

## Mål
Appen är ren WPF. Varken WinForms, `WindowsFormsHost` eller `Desk` finns kvar, och dokumentationen och releasen är kompletta.

## Omfattning
- Ta bort `UI/Desk*.cs`, `UI/AppTheme.cs`, `UI/ThemedComboBox.cs`, `LegacyWorkspace` och övriga kvarvarande WinForms-filer. Ta även bort `UseWindowsForms` ur csproj om inget behöver det.
- Rensa de WinForms-specifika proven i `Checks/Program.cs` och ersätt dem med WPF-motsvarigheter. Ingen täckning får försvinna.
- **BOM-felet i Windows PowerShell 5.1.** `SearchModule.ps1`/`--search-api` ska tåla UTF-8-BOM i stdin. Felsök enligt systematic-dotnet-debugging.
- Uppdatera Agents.md: ta bort "WinForms-app", uppdatera testgruppstabellen (inklusive `djset` och WPF-grupper) och projektgränserna.
- Uppdatera Kodkarta.md och Anvandarhandbok.md så att de följer det nya gränssnittet.
- Sätt alla områden till Klart i Omskrivningsplan.md.
- Kör en full releasekontroll enligt Agents.md och publicera till `Release\` och `Release\omrade-8\`.

## Bevara
- All användardata, `settings.json` (även äldre format), `--search-api`, PowerShell-modulen och QuickPlay.

## Tester
- `--all`, `SearchModule.ps1` i PowerShell 5.1 och 7, samt ren start på en kopia av befintlig `%LOCALAPPDATA%\MyLibrary`.
- Manuell DPI- och RDP-kontroll av användaren.

## Risker
- Dold användning av WinForms-typer, till exempel `System.Drawing` eller `Clipboard`. Sök igenom hela lösningen innan borttagningen.
