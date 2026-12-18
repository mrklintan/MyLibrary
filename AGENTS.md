# MyLibrary

## Börja här

1. Sök efter uppgiften i [kodkartans snabbval](Doc/Kodkarta.md#snabbval-för-återanvändning). Exempel från projektroten är `rg -n -i 'filnamnsmall' Doc/Kodkarta.md`. Läs träffen och öppna relevant metod. Filregistret är ett uppslagsverk.
2. Kontrollera vad som redan fungerar. Följ ett befintligt kommando till metoden som äger beteendet och närmaste test. Sök både UI-ord och metodnamn. `LibraryWorkspace` och `Library` är partiella klasser. Sök i respektive katalog.
3. **Liten uppgift** – rätta där beteendet ägs. Om en ny meny ska göra samma sak som en befintlig knapp, koppla till samma kommando. Sluta leta när du har hittat ägare, berörda anropare och kontroll.
4. **Delat beteende** – identifiera vilka anropare och lagrade data som påverkas. Dela större jobb i verifierbara delar med ett konkret slutmål per del. Utöka sökningen vid en faktisk beroendekedja eller ett testfel.
5. Kontrollera diffen och redovisa resultat och kvarstående osäkerhet. Undvik sidostädning, nya lager och extra fall utan stöd i uppgiften, ett reproducerat fel eller ett befintligt kontrakt.

Arbeta själv om användaren inte begär [flera agenter](.agents/skills/mylibrary-agentflode/SKILL.md). Läs bara aktuell skill. Granskning är ett separat uppdrag.

| Uppgift | Ingång |
|---|---|
| Kod, skript, XAML eller test | [Ändra kod](.agents/skills/new-or-edit-code/SKILL.md) |
| Granska utan ändring | [Kod](.agents/skills/review-code/SKILL.md) eller [UX](.agents/skills/review-ux/SKILL.md) |
| Verifiera eller bygga | [Testgrupper](.agents/skills/mylibrary-test/SKILL.md) och vid debugbygge [debug](.agents/skills/mylibrary-debug/SKILL.md) |
| Lokal Windows-release | [Release](.agents/skills/mylibrary-release/SKILL.md) med hela sviten och båda PowerShell-värdarna |
| UI-beteende eller hjälptext | [Detaljerad handbok](Doc/Anvandarhandbok.md) och för HTML [handboksskillen](.agents/skills/mylibrary-handbok/SKILL.md) |
| PowerShell-kontrakt | [Modulreferens](src/MyLibrary_psd1.md) |

För kodändring, kodgranskning och UX-granskning kräver projektet `better-csharp-apps`. Använd respektive skill.

## Projektgränser

WPF-app med engelska som standard samt spanska och svenska i `src/Shell`. `src/Core` äger skanning, sökning och SQLite. MyLibrary skickar mappen till QuickPlay. Mottagning, uppspelning i QuickPlay och dess fönster hör till spelarens eget projekt (`C:\Git\QuickPlay` på denna dator). Den interna spelaren finns i MyLibrary.

Sök i källor. Hoppa över `bin`, `obj`, `debug`, `Release`, genererad HTML och den arkiverade WPF-planen vid vanligt arbete. Använd temporära testdata. Kör appen för prov med `--data-directory` mot en separat testmapp.

## Beteenden att bevara

- **Filer och taggar.** Biblioteket omfattar `.mp3`, `.aif` och `.wav`, oberoende av skiftläge. WAV visas med filnamnsstammen som titel och saknar redigerbara taggar. För MP3 och AIF läser skannern ID3v2 med ID3v1 som reserv. Håll visningsvärden åtskilda från normaliserad söktext. Flervärden i redigerbara taggceller använder exakt ` / `.
- **Sökning.** GUI och PowerShell ska bygga samma parametriserade SQL. Regelordning, normalisering och visningsnamn finns i sökmotorn. Vid fältändringar, följ även skannerns fältordning, SQLite-projektionen, cellens läsning/skrivning och PowerShell-modulens `ValidateSet`.
- **Skanning.** Publicera radändringar efter databasens commit. Återanvänd den bundna tabellen vid bakgrundsuppdatering. En oförändrad skanning ska lämna rader, markering och pågående cellredigering ifred. Manuell skanning ska fungera med avstängd bakgrundsskanning.
- **Cellkommandon.** Tangenter i listan och tangenter i textredigeraren har olika betydelse. Vid Tab följer nästa cell synliga redigerbara kolumners `DisplayIndex`. Knyt åtgärden till filens sökväg och fältnamn eftersom sortering och filtrering kan ändra radindex.
- **Ändringar på disk.** En taggredigering, ett namnbyte och en flytt har olika kodvägar. Samordna fil och SQLite även vid fel. Bevara ångra och gör om via befintlig historik. En flyttad rad kan ligga kvar i aktuell vy efter att filen lämnat mappurvalet.
- **Inställningar.** Nya egenskaper behöver ett rimligt standardvärde även för äldre `settings.json`. MyLibrary återställer fönsterlayout. QuickPlay sparar storlek och maximering men låter Windows placera fönstret.

- **Virtuell export.** Hämta hela den valda nodens innehåll via `LibraryExport.Run`. Vid platt kopiering ska även olika källfiler med identiska namn bevaras. Testa detta med två vanliga källmappar. För export omfattar den automatiska kontrollen egna bibliotek och sparade sökningar. Dublettresultat granskas manuellt om sådan kontroll efterfrågas.

## Håll vägarna aktuella

Uppdatera berörd rad i kodkartan när filer eller anropskedjor ändras. Vid ändrat UI-beteende uppdateras handboken. Uppdatera språkens källor under `Doc/Handbok` och bygg `Doc/handbook_en.html`, `Doc/Manual_es.html` och `Doc/Handbok_sv.html` genom handboksskillen. Redigera aldrig genererad HTML direkt. Vid nya testgrupper, håll testskillen och debugskriptets filval i synk. För rena dokumentändringar räcker kontroll av länkar, kommandon och källhänvisningar.
