# Arbeta med MyLibrary

**Börja med uppgiften i [kodkartan](Doc/Kodkarta.md).** Följ den angivna anropskedjan och öppna de länkade källfilerna. [Användarhandboken](Doc/Anvandarhandbok.md) beskriver förväntat beteende i UI. [Modulreferensen](MyLibrary_psd1.md) beskriver det publika PowerShell-kontraktet.

## Projektgränser

MyLibrary är en svensk WinForms-app för Windows med separat skanner, sökmotor och SQLite-lager. `Desk` och `Library` är partiella klasser fördelade på flera filer efter uppgift. Redigera källorna i projektroten och dess källkataloger. `bin`, `obj` och `Release` innehåller byggresultat.

QuickPlay har eget källprojekt i `C:\Git\QuickPlay` på denna arbetsstation. MyLibrary äger kommandot som skickar en mapp till spelaren. QuickPlay äger mottagningen, uppspelningen och sitt fönster. `Release\QuickPlay` är en publicerad kopia. En publicering av MyLibrary bygger dess PowerShell-modul tillsammans med appen men bygger inte om spelaren.

## Beteenden att bevara

- **Filer och taggar.** Biblioteket omfattar `.mp3`, `.aif` och `.wav`, oberoende av skiftläge. WAV visas med filnamnsstammen som titel och saknar redigerbara taggar. För MP3 och AIF läser skannern ID3v2 med ID3v1 som reserv. Håll visningsvärden åtskilda från normaliserad söktext. Flervärden i redigerbara taggceller använder exakt ` / `.
- **Sökning.** GUI och PowerShell ska bygga samma parametriserade SQL. Regelordning, normalisering och visningsnamn finns i sökmotorn. Vid fältändringar, följ även skannerns fältordning, SQLite-projektionen, cellens läsning/skrivning och PowerShell-modulens `ValidateSet`.
- **Skanning.** Publicera radändringar efter databasens commit. Återanvänd den bundna tabellen vid bakgrundsuppdatering. En oförändrad skanning ska lämna rader, markering och pågående cellredigering ifred. Manuell skanning ska fungera med avstängd bakgrundsskanning.
- **Cellkommandon.** Tangenter i listan och tangenter i textredigeraren har olika betydelse. Vid Tab följer nästa cell synliga redigerbara kolumners `DisplayIndex`. Knyt åtgärden till filens sökväg och fältnamn eftersom sortering och filtrering kan ändra radindex.
- **Ändringar på disk.** En taggredigering, ett namnbyte och en flytt har olika kodvägar. Samordna fil och SQLite även vid fel. Behåll senaste celländringens ångermöjlighet. En flyttad rad kan ligga kvar i aktuell vy efter att filen lämnat mappurvalet.
- **Inställningar.** Nya egenskaper behöver ett rimligt standardvärde även för äldre `settings.json`. MyLibrary återställer fönsterlayout. QuickPlay sparar storlek och maximering men låter Windows placera fönstret.

- **Virtuell export.** Hämta hela den valda nodens innehåll via `LibraryExport.Run`. Vid platt kopiering ska även olika källfiler med identiska namn bevaras. Testa detta med två vanliga källmappar. För export omfattar den automatiska kontrollen egna bibliotek och sparade sökningar. Dublettresultat granskas manuellt om sådan kontroll efterfrågas.

## Välj tester efter ändringen

Använd [MyLibrarys testskill](.agents/skills/mylibrary-test/SKILL.md) när du bygger, verifierar eller förbereder en release. Vid vanlig utveckling kör du bara grupper som täcker ändrat beteende och berörda anropare. Använd testprogrammet med temporära filer i första hand. För rena dokumentändringar räcker kontroll mot källkod, kommandon och länkar.

Kör från projektroten på Windows. En vanlig kompilering är `dotnet build MyLibrary.csproj`. Kontrollprogrammet visar gruppnamnen med `dotnet run --project Checks/Checks.csproj -- --list`. Exempel för ändringar som påverkar sökning och sparade vyer:

```powershell
dotnet run --project Checks/Checks.csproj -- search views
```

| Grupp | Välj vid ändringar i |
|---|---|
| `shell` | Skalöppning, långa sökvägar och filmarkering i Utforskaren |
| `media` | WAV, kvalitetsmarkering, samtidig skanning och flytt, modal förloppsdialog |
| `index` | Medieuppgifter, schema och omläsning av äldre index |
| `views` | Fältval och lagring av virtuella sökningar och dublettgrupper |
| `collections` | Egna biblioteksmappar, släppmål, fillänkar och mappflytt |
| `navigation` | Cache före delta, mappkön, förtur vid mappbyte och F5 |
| `pause` | Skannerns avbrott, sparad kö och återupptagning |
| `genres` | Genre Cleanup, förhandsvisning, sammanslagning och flerstegsångring |
| `tags` | ID3-läsning, cellskrivning och ångring av taggar |
| `search` | Enkel och avancerad sökning, normalisering och mappfilter |
| `export` | M3U, CSV och platt kopiering från egna bibliotek och sparade sökningar |
| `files` | Flytt, namnbyte, filkrockar och städning av index efter diskändringar |
| `duplicates` | Dublettgranskning, markeringssökning, papperskorg och överlappande rötter |
| `main` | Huvudfönster, cellredigering, skanningsuppdateringar, menyer, paneler och inställningar |

Vid ändringar i PowerShell-kontraktet eller delad SQL, kör även `Checks/SearchModule.ps1` mot de nybyggda modulfilerna. Skriptet kräver `python` i PATH. Ange `-ModulePath` för en lokal byggkopia.

## Release

Leverera releasebyggen i projektets `Release\`, med versionsundermapp vid behov. Leverera debugbyggen endast på uttrycklig begäran.

Som standard vid en release ska hela C#-sviten och modultesterna i både Windows PowerShell 5.1 och PowerShell 7 gå igenom innan paketet lämnas ut. `-c Release` väljer en byggkonfiguration och kan även användas för en riktad utvecklingskontroll. När användaren undantar ett testområde väljer du grupper som respekterar avgränsningen och anger vad som verifierats. Följande kommandon gäller en full releasekontroll från projektroten. Avbryt vid första fel.

```powershell
dotnet run --project Checks/Checks.csproj -c Release -- --all
dotnet publish MyLibrary.csproj -c Release -r win-x64 --self-contained false -o Release
powershell -NoProfile -File Checks/SearchModule.ps1
pwsh -NoProfile -File Checks/SearchModule.ps1
```

Uppdatera användarhandboken när beteendet ändras och kodkartan när källfiler eller anropskedjor ändras.
