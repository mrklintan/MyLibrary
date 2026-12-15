# Arbeta med MyLibrary

**Börja med uppgiften i [kodkartan](Doc/Kodkarta.md).** Följ den angivna anropskedjan och öppna de länkade källfilerna. [Användarhandboken](Doc/Anvandarhandbok.md) beskriver förväntat beteende i UI. [Modulreferensen](src/MyLibrary_psd1.md) beskriver det publika PowerShell-kontraktet. Omskrivningen till WPF följer [omskrivningsplanen](Doc/Omarbetning-done/Omskrivningsplan.md).

## Projektgränser

MyLibrary är en svensk WPF-app (WPF-UI) för Windows med separat skanner, sökmotor och SQLite-lager i `Core`. `LibraryWorkspace` och `Library` är partiella klasser fördelade på flera filer efter uppgift. Källkoden ligger i `src` och dokumentationen i `Doc`. `bin`, `obj` och `Release` innehåller byggresultat.

QuickPlay har eget källprojekt i `C:\Git\QuickPlay` på denna arbetsstation. MyLibrary äger kommandot som skickar en mapp till spelaren. QuickPlay äger mottagningen, uppspelningen och sitt fönster. `Release\QuickPlay` är en publicerad kopia. En publicering av MyLibrary bygger dess PowerShell-modul tillsammans med appen men bygger inte om spelaren.

## Välj arbetsskill

Välj skill efter vilket slags arbete uppgiften gäller. Ladda den innan arbetet börjar.

| Arbete | Skill |
|---|---|
| Skriva eller ändra kod, tester eller skript | [New-or-Edit-Code](.agents/skills/new-or-edit-code/SKILL.md) |
| Kodgranskning | [Review-Code](.agents/skills/review-code/SKILL.md) |
| UX-granskning | [Review-UX](.agents/skills/review-ux/SKILL.md) |

Var och en av dessa tre skills laddar de skills i pluginen `better-csharp-apps` som behövs för rollen. Om pluginen saknas pausar arbetet. Bygg, test, release och handbok har egna skills, som beskrivs nedan.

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

Kör från projektroten på Windows. En vanlig kompilering är `dotnet build src/MyLibrary.csproj`. Kontrollprogrammet visar gruppnamnen med `dotnet run --project src/Checks/Checks.csproj -- --list`. Exempel för ändringar som påverkar sökning och sparade vyer:

```powershell
dotnet run --project src/Checks/Checks.csproj -- search views
```

| Grupp | Välj vid ändringar i |
|---|---|
| `shell` | Skalöppning, långa sökvägar och filmarkering i Utforskaren |
| `media` | WAV, kvalitetsmarkering, samtidig skanning och flytt, modal förloppsdialog |
| `index` | Medieuppgifter, schema och omläsning av äldre index |
| `views` | Fältval och lagring av virtuella sökningar och dublettgrupper |
| `collections` | Egna biblioteksmappar, släppmål, fillänkar och mappflytt |
| `navigation` | Cache före delta, mappkön, förtur vid mappbyte, F5 och WPF-skalets mappträd |
| `pause` | Skannerns avbrott, sparad kö och återupptagning |
| `genres` | Genre Cleanup, förhandsvisning, sammanslagning och flerstegsångring |
| `tags` | ID3-läsning, cellskrivning och ångring av taggar |
| `search` | Enkel och avancerad sökning, normalisering och mappfilter |
| `export` | M3U, CSV och platt kopiering från egna bibliotek och sparade sökningar samt Taggar och filnamn (mallar, Döp om filer från taggar, Läs taggar från filnamn) |
| `files` | Flytt, namnbyte, filkrockar och städning av index efter diskändringar |
| `duplicates` | Dublettgranskning, markeringssökning, papperskorg och överlappande rötter |
| `main` | Huvudfönster, cellredigering, skanningsuppdateringar, menyer, paneler och inställningar. Kör även WPF-skalet i en egen process (`WpfShellChecks`) |

Vid ändringar i PowerShell-kontraktet eller delad SQL, kör även `src/Checks/SearchModule.ps1` mot de nybyggda modulfilerna. Skriptet kräver `python` i PATH. Ange `-ModulePath` för en lokal byggkopia.

## Release

Leverera releasebyggen i projektets `Release\`, som bara innehåller den senaste releasen: en enda `MyLibrary.exe` för Windows x64 (self-contained) med `PowerShell\`, `QuickPlay\` och `Handbok.html` bredvid. Debugbyggen hamnar i `debug\`, som bara innehåller det senaste bygget och ignoreras av git.

Följ [releaseskillen](.agents/skills/mylibrary-release/SKILL.md). Den uppdaterar handboken och kodkartan och kör sedan hela C#-sviten, publiceringen och modultesterna i både Windows PowerShell 5.1 och PowerShell 7. Skriptet avbryter vid första fel. När användaren undantar ett testområde väljer du grupper som respekterar avgränsningen och anger vad som verifierats.

```powershell
pwsh -NoProfile -File .agents/skills/mylibrary-release/release.ps1
```

Vid vanlig utveckling bygger [debugskillen](.agents/skills/mylibrary-debug/SKILL.md) till `debug\` och kör de grupper som täcker ändrade filer:

```powershell
pwsh -NoProfile -File .agents/skills/mylibrary-debug/debug.ps1
```

Uppdatera användarhandboken när beteendet ändras och kodkartan när källfiler eller anropskedjor ändras. Den fristående `Doc\Handbok.html` byggs med [handbokens skill](.agents/skills/mylibrary-handbok/SKILL.md). Redigera inte HTML-filen direkt.
