# Område 1 – Kärnbibliotek (historik)

Status: Klart och godkänt av användaren. Release `Release\omrade-1\MyLibrary.exe`.

## Mål
Lyft ut data, sökning, skanning och taggar ur WinForms-appen till ett eget bibliotek, frikopplat från UI. WPF-skalet och senare områden bygger på det.

## Genomfört
- Nytt projekt `Core\MyLibrary.Core.csproj` med Microsoft.Data.Sqlite 10.0.15 och TagLibSharp 2.3.0.
- Appen och Checks använder Core. Beteende, databasschema och `settings.json` är oförändrade.
- `--search-api` och PowerShell-modulen fungerar som tidigare.
- QuickPlay följer med releasen oförändrad.

## Granskning
- Iteration 1: Kodgranskaren och UX-granskaren gav båda Godkänt.
- Alla 15 Checks-grupper är gröna. SearchModule.ps1 är grön i PowerShell 5.1 och 7.
- Kvarstående fynd **Område 1 Kod F1**: för bred `InternalsVisibleTo` i Core. Åtgärdat i område 2.

## Release
- Framework-dependent publicering, som kräver .NET 10 Desktop Runtime x64.
- Release-kontroll: `--all` i Release, samt modulprovet mot paketet i PowerShell 5.1 och 7.
- Användarens rökprov av releasen skapade `%LOCALAPPDATA%\MyLibrary` kl. 10:32. Det är användarens testdata och behålls.
