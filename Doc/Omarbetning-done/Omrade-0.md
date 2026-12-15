# Område 0 – Baslinje (historik)

Status: Klart.

## Mål
Mät nuläget innan något skrivs om, så att senare områden kan jämföras mot det och regressioner syns.

## Genomfört
- Bygget av den aktuella arbetskopian är grönt, inklusive ocommittade och ospårade filer (DJ-set, player/Audio).
- Alla 15 Checks-grupper är dokumenterade: shell, media, index, views, pause, tags, genres, search, files, duplicates, main, navigation, collections, export och djset. Release-kontrollen körs med `--all`.
- PowerShell-kontrollen `src/Checks/SearchModule.ps1` körs mot `--search-api` och kräver python.
- Releaseflödet är dokumenterat i Agents.md.

## Kartläggning av ursprungsappen
- WinForms på net10.0-windows. `Desk` är en partial "god form" i 13 filer under `UI/`.
- Data/, Search/Engine och Scanning/Scanner innehåller logiken.
- Audio/ använder BASS (`bass.dll`, icke-kommersiell licens). DJ-set består av DjSetForm, DjSetMatcher, DjPlaylists, PreviewPlayer och WaveformCache.
- Externa kontrakt:
  - `--search-api` (`App/SearchApi.cs`), som PowerShell-modulen `PowerShell/MyLibrary.psm1` använder.
  - QuickPlay via named pipe och `Release\QuickPlay\QuickPlay.WinUI.exe`.
- Användardata: `%LOCALAPPDATA%\MyLibrary\library.sqlite` (WAL, schemat migreras i `Library.Init`), `settings.json` och `settings.json.scan`.

## Kända problem vid baslinjen
- Två `--all`-körningar gav flakiga WinForms-prov på olika ställen: Genre Cleanup steg 3 och djset/mellanslag. De ska åtgärdas i område 6 respektive 7.
- I Windows PowerShell 5.1 fallerar SearchModule.ps1 när stdin innehåller UTF-8-BOM (`0xEF`). Den passerar utan BOM och i PowerShell 7. Åtgärdas i område 8.

## Beslut som togs
- UI migreras till WPF.
- Arbetet utgår från arbetskopian. Ingen push, inga PR:er och ingen uppladdning från den här datorn.
- Checks-harnessen behålls som testramverk.
- Leveranser görs i stora områden med en samlad granskning per område, utan microgranskningar.
- Arbetsflödet med Planerare, Kodare, Kodgranskare och UX-granskare beskrivs i `.agents/skills/mylibrary-agentflode/SKILL.md`. Agenterna pausar och skickar STATUS efter varje granskningsrunda.
