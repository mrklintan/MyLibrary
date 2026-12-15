# Område 7 – DJ-set och förhandslyssning

Status: Klart efter 2 iterationer; båda granskarna godkände iteration 2. Lokal release: `Release\omrade-7\`. Gemensamma klart-kriterier finns i [README](README.md). Bygger på område 3–5.

Koden finns delvis bara i arbetskopian, ocommittad eller ospårad. Den ska användas som den är, och ingenting får pushas.

## Mål
DJ-set-fönstret, matchningen, spellistorna och förhandsspelaren flyttas till WPF med vågform och BASS-uppspelning.

## Omfattning
- **DJ-set-vy** (`UI/DjSetForm.cs` och `UI/DjSetFilters.cs`). WPF-dokumentflik eller fönster i AvalonDock, utan fasta pixelmått (Område 2 Kod K3).
- **Matchning och spellistor** (`Core/Search/DjSetMatcher.cs` och `Core/Data/DjPlaylists.cs`). DJ-märken i listan (`UI/DjBadges.cs`).
- **Förhandslyssning** (`UI/PreviewPlayer.cs`, `Core/Audio/BassAudio.cs`, `IPreviewAudio` och `WaveformCache.cs`). En spelarkontroll i WPF med vågform som är DPI-skarp.
- **QuickPlay.** Kommandot som skickar en mapp till QuickPlay via named pipe, med processtart av `QuickPlay\QuickPlay.WinUI.exe` som reserv. Endast MyLibrarys sida.
- **Område 2 Kod K5.** DjSetForm kopierar kolumnbredder innan `ColumnsInDip`-migreringen har körts. Den nya vyn ska läsa de redan migrerade bredderna.
- **Flakigt prov: djset/mellanslag.** Felsök enligt systematic-dotnet-debugging och skriv om provet mot WPF-vägen.

## Spelaren enligt användarens önskemål 5b
Användaren har godkänt hela planen, även spolningen med piltangenter och WPF-UI-ikonerna.

1. En markerad låt i sökresultatet eller i den nedre setlistan i Skapa DJ set kan spelas i spelaren. Mellanslag spelar den markerade låten i den lista som har fokus.
2. En Stopp-knapp stoppar uppspelningen och tar bort låten ur spelaren. Vågformen töms, knapparna inaktiveras och play-ikonen visas igen.
3. Utformning: | play/paus | stopp | vågform |. WPF-UI-ikoner i stället för text. Runda knappar på cirka 40×40 med tydlig hovring och fokus (minst 3:1) i båda teman och verktygstips. Huvudfönstret och DJ-setet använder samma spelarkontroll.
4. Vänster- och högerpil spolar 15 s bakåt respektive framåt när en låt är laddad. Pilarna fungerar överallt utom i textrutor, vid cellredigering, i rullgardinslistor och i mappträdet. Spolningen stannar vid låtens början och slut.
5. Tester i Checks för spolning vid början och slut, att Stopp tar bort låten och att pilarna ignoreras i textrutor. UX-bilder av spelaren i båda teman.

## Bevara
- `Audio\bass.dll`. Licensen gäller endast icke-kommersiell användning och får inte bytas utan beslut.
- Befintliga DJ-spellistor och vågformscachen.
- QuickPlay-kontraktet. QuickPlay själv (`C:\Git\QuickPlay`) ändras inte.

## Tester
- Checks-grupperna `djset`, `main`, `search` och `media`.
- Kör `djset` minst 5 gånger i följd utan fel.

## Risker
- Uppspelningen kräver ljudenhet och kan inte verifieras helt automatiskt. Användaren gör en manuell kontroll.
- Vågformsrendering vid hög DPI och prestanda vid långa spår.
