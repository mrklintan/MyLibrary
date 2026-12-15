# TODO: Språkstöd (uppskjutet)

**Status: uppskjutet 2026-12-10 på användarens begäran.** Inget av detta är påbörjat. Arbetet får inte starta automatiskt efter andra områden. **Ett nytt användarbeslut krävs innan arbetet startar.**

Dokumentet är fristående. Det sammanfattar den godkända specifikationen för språkstöd, hur nuläget ser ut och kända risker.

## Nuläge

- Det finns inga resursfiler. Flera hundra svenska strängar ligger direkt i XAML och C#.
- Ribbonen använder Fluent.Ribbons inbyggda svenska plus egna rättelser i `src/Shell/SwedishRibbonLocalization.cs`. Fluent.Ribbon har redan engelska, tyska, franska och spanska inbyggda.
- **Svenska ord används som nycklar i data:**
  - Kolumnnamn som "Filnamn", "Titel" och "Sökväg" används som nycklar i koden, till exempel `row["Sökväg"]`.
  - Sparade sökvillkor lagrar "Titel", "Innehåller" och "ELLER" (sökmotorn i `src/Core/Search`).
  - Inställningar lagrar till exempel "Titel" och "Alla vanliga".
  - CSV-rubrikerna kommer från kolumnnamnen.
- Ungefär 70 kontroller i Checks letar efter svensk synlig text.

## Specifikation

### Format

- `.resx` med **en fil per språk och modul**. Det är .NET-standard, fungerar med Visual Studios resursredigerare och är lätt att lämna till en översättare.
- Modulerna är Programmet (Shell/App), Core och TagFileNames. Varje modul får `Strings.resx` (svenska, grund) samt `Strings.en.resx`, `Strings.de.resx`, `Strings.fr.resx` och `Strings.es.resx`.
- Svenska är grundspråket, så de befintliga texterna fungerar som reserv.

### Omfattning

- **Alla** strängar i gränssnittet läses från resurserna: XAML, statusrader, dialoger, felmeddelanden och fönstertitlar.
- Ribbonens egna texter använder Fluent.Ribbons inbyggda språk.
- Datum och tal formateras enligt valt språk.
- **Interna datanycklar, sökningar och API ändras inte:**
  - Kolumnnamn, sparade sökvillkor och lagrade inställningsvärden behåller sina nuvarande värden.
  - Bara visningen översätts, via en mappning från nyckel till text.
  - Gamla sparade sökningar och inställningar fungerar därför oförändrat.
  - Kontraktet för `--search-api` och PowerShell-modulen ändras inte.
- **CSV-rubriker** följer valt språk.

### Val av språk och migrering

- **Inställningar → Språk:** Svenska, English, Deutsch, Français och Español.
- Befintliga användare behåller svenska. En äldre `settings.json` utan språkinställning tolkas som svenska.
- En ny installation följer Windows språk om det är ett av de fem, annars engelska.

### Byte under körning

Språket byts **direkt, utan omstart**:

- XAML-texterna, ribbonen (Fluent.Ribbon stöder byte under körning), dockningspanelernas rubriker och kolumnrubrikerna byts direkt.
- Statusraden får nytt språk vid nästa meddelande. Öppna dialoger får det nästa gång de öppnas.

### Tester (Checks)

- Befintliga Checks körs alltid med svenska, så alla befintliga kontroller gäller oförändrade.
- Språktesterna har egna kontroller som väljer språk själva:
  - en nyckelkontroll som fångar saknade nycklar i något språk;
  - start på engelska;
  - språkbyte under körning;
  - CSV-rubriker per språk.

### Dokumentation

- Handboken (`Doc/Anvandarhandbok.md` och `Doc/Handbok.html`) och README finns på **svenska och engelska**.
- Releasen får båda handböckerna.
- `Doc/Kodkarta.md` förblir på svenska, eftersom den är för utvecklare.

### Översättning och UX-granskning

- Kodaren gör översättningarna. De bör granskas av någon som kan språket.
- Tyska och franska texter är ofta längre. UX-granskaren kontrollerar layouten på engelska och tyska, med skärmbilder.

### Klart när

- Inga hårdkodade gränssnittssträngar finns kvar.
- Alla fem språk har samma nycklar, och en kontroll i Checks fångar saknade nycklar.
- Checks körs med svenska och är gröna.
- Ett starttest körs på engelska.
- Skärmbilder på engelska och tyska är granskade.

## Risker

1. **Svenska nycklar i data.** Visning och nycklar måste separeras noggrant. Annars slutar sparade sökningar, kolumnval och inställningar att fungera på andra språk. Detta är den största regressionsrisken. Kontrollera även skannerns fältordning, SQLite-projektionen, cellernas läsning och skrivning samt PowerShell-modulens `ValidateSet`.
2. **Översättningskvalitet och layout** på tyska och franska, där texterna ofta är längre.

## Uppskjutet UX-fynd K4: datumformat i Ångerhistorik

Ångerhistoriken (`src/Shell/Dialogs/HistoryWindow.cs`) formaterar datum med formatet `"g"` och processens kultur. På en engelsk Windows visas till exempel "12/10/2026 4:29 PM". Fyndet sköts upp till språkarbetet. Då ska historiken följa valt språk, och med svenska visas "2026-12-10 16:29" (sv-SE). Kontrollera samma sak för andra datum i appen.

**Tider:** Databasen sparar tider i UTC, vilket redan görs i dag. Core skickar tider vidare i UTC (`UndoHistory` gör i dag om dem till lokal tid på rad 201 och behöver ändras). Gränssnittet gör om dem till lokal tidszon och formaterar dem enligt valt språk. Det gäller även loggnamn, standardnamn som ”Sök 2026-12-10” och tiden för senaste skanning i statusraden.