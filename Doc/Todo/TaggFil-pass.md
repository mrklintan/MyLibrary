# Implementeringsplan för taggar, filnamn och export

**Status** 12 av 12 pass klara. Slutbygget av MyLibrary gick igenom utan varningar eller fel.

[Godkänt originalförslag med exempel och matchningstabell](TaggFil.md) · [Kodkarta](../Kodkarta.md)

## Beslut som gäller före originalförslaget

### Lagring, sortering och filnamn

- **Fil → Tagg.** Låt TagLibSharp läsa och skriva Spår och Disk som tal. Bevara befintliga totalantal. Både `1` och `01` är godkända representationer av samma nummer. Ingen särskild hantering av rå ID3-text behövs för att behålla nollor.
- **Matchning.** I exemplen för enkel mall och regex är `01` den fångade texten. Jämför värdet numeriskt med den befintliga taggen. Om den redan är `1` ska fältet visas som oförändrat.
- **Kolumner.** Sortera både Spår och Disk numeriskt i båda riktningarna, oavsett hur numret är skrivet i filen.
- **Tagg → Fil och kopiering med namnbyte.** Nollutfyllnaden görs när målfilnamnet skapas. För spår 1 ska automatisk formatering ge exempelvis `01 - Africa.mp3` vid 12 spår och `001 - Africa.mp3` vid 120 spår. Taggarna lämnas orörda.

### Automatisk bredd för album och spellistor

Saknas totalantal används högsta kända spårnummer inom respektive album och disk **eller spellista**. Vid arbete från en spellista används hela den aktuella spellistan som underlag för spår som saknar totalantal. Annars används albumet och disken. Ett mindre urval för bearbetning ändrar inte den automatiska bredden. Endast valda filer bearbetas vid en urvalsåtgärd.

I automatiskt läge har Spår minst två siffror och tillräcklig bredd för totalantalet eller det högsta kända spårnumret. Nr följer befintlig listordning. Disk har minst en siffra. Ett uttryckligt val av bredd anger minsta bredd. Ingen siffra får kapas.

| Kontroll i automatiskt läge | Förväntat resultat |
|---|---|
| Spår 1/99 respektive 1/100 | 01 respektive 001 |
| Spår 1 utan totalantal, högsta spår 120 på samma disk | 001 |
| Samma album, annan disk med högsta spår 12, inget totalantal | 01 |
| Spellista med 120 låtar, högsta spår 12, inget totalantal, första raden har spår 1 | Nr 001, Spår 01 |
| Spellista med 12 låtar, högsta spår 120, endast spår 1 valt, inget totalantal | Spår 001 |
| Samma spellista, men vald fil har 1/12 | Spår 01 |
| Spår saknas | Visa att värdet saknas. Ersätt aldrig med Nr. |

## Arbetssätt och återstart

- Kör passen i ordning. Kontrollera befintligt beteende, gör ändringen och kör riktade tester i varje pass. Använd temporära musikfiler och en separat datamapp.
- Lägg till svenska, engelska och spanska UI-resurser när texten införs. Håll stabila fält-id:n oberoende av språk. Uppdatera berörda dokument och kodkartan löpande.
- Kryssa för ett pass när kontrollen är godkänd. Uppdatera status högst upp och loggen längst ned. Vid paus mitt i ett pass, lämna rutan öppen och skriv exakt var arbetet fortsätter.

## Pass

### P01–P04 · Nummer och filnamn

- [x] **P01 – Inventering och specifikation.** Följ [mallfälten](../../src/TagFileNames/FileNameTemplate.cs), [taggredigeringen](../../src/Core/Data/CellEdit.cs) och [förhandsgranskningen](../../src/Core/App/TagFileTargets.cs). Dokumentera hur TagLibSharps numeriska värden och totalantal går från fil till index och tillbaka. Fastställ hur album identifieras när metadata saknas och hur motstridiga totalantal hanteras. Kontrollera dagens beteende med tillfälliga MP3- och AIF-filer och spara utfallet.
- [x] **P02 – ID3.** Läs och skriv TRCK och TPOS via TagLibSharps nummer och totalantal. Läs tillbaka med TagLibSharp efter skrivning och efter redigering av ett annat fält. Vid import av `01` över `2/12` ska spårnumret bli 1, totalantalet förbli 12 och disk 2 av 3 bevaras. Godkänn både `1/12` och `01/12`. WAV ska förbli utan redigerbara taggar.
- [x] **P03 – Bibliotek och sökning.** Uppgradera befintligt SQLite-index och fyll i nya värden även för tidigare skannade filer. Följ skanner, projektion, redigerbar kolumn, sökmotor och PowerShell-modul. Testa nytt och äldre index, tomma värden och samma sökresultat i GUI och båda PowerShell-värdarna. Kontrollera efter omskanning att både Spår och Disk sorteras 1, 2, 10 stigande och 10, 2, 1 fallande även med blandade värden som `01`, `2` och `10`.
- [x] **P04 – Tagg → Fil och Export.** Återanvänd samma formatering i namnbyte och kopiering med mall. Inför breddval i den delade mallredigeraren. Testa hela tabellen ovan i både namnbyte och kopiering med namnbyte, mappmallen CD följd av Disk, oförändrade äldre Nr-mallar och namnkrockar. Kontrollera att förhandsvisade mål blir de faktiska filnamnen och att exporten behåller spellistans ordning.

### P05–P08 · Fil → Tagg

- [x] **P05 – Mönstermotor.** Utöka [FileToTag](../../src/TagFileNames/FileToTag.cs) för Spår och Disk. Tolka `*`, `?` och `#` inom nummermönstret. Fasta delar måste matcha och ingår inte i värdet. Tillåt angränsande fält när delningen är entydig. Testa varje cell i originalets matchningstabell för båda fälten, kombinationen 201 → 2 och 01, mappar, fel prefix och tvetydiga delningar.
- [x] **P06 – Enkel mall.** Lägg till förval och eget mönster i [TemplatePanel](../../src/Shell/Dialogs/TemplatePanel.cs). Visa resultat direkt på användarens urval. Verifiera att `1?#` ger 01 för 101 och ingen träff för 201, samt omvänt för `2?#`. Kontrollera att äldre mallar och Ignorera fungerar.
- [x] **P07 – Regex och grupper.** Lägg till ett valbart läge för hela filnamnet utan filändelse. Koppla numrerade och namngivna grupper till skrivbara fält eller Ignorera. Föreslå kända fält och tillåt omkoppling. Använd tidsgräns och gemensam validering. Testa båda uttrycken i originalet, felaktig syntax, dubbla mål, utebliven valfri grupp och timeout. En utebliven grupp får inte tömma en tagg.
- [x] **P08 – Visuell byggare.** Låt användaren markera delar av ett exempel och välja verktygen i originalets avsnitt 6. Skydda fasta specialtecken och visa gruppernas värden direkt. Konvertera enkla mallar till regex utan att förlora originalet. Bygg Toto-exemplet utan manuell regex och jämför med enkel mall. Testa även punkter, parenteser och hakparenteser.

### P09–P12 · Återanvändning och slutkontroll

- [x] **P09 – Sparade mallar.** Spara namn, riktning, läge, fält, bredd, mönster och gruppkopplingar. Prova att skapa, döpa om och återöppna båda typerna efter omstart och språkbyte. Kontrollera äldre inställningar utan sparade mallar.
- [x] **P10 – Gemensam förhandsgranskning.** Visa gamla och nya värden samt de fem filtren från avsnitt 7. Kontrollera att `01` och `1` räknas som samma nummer i båda importlägena och att enbart olika nollutfyllnad inte utlöser skrivning. Filtrering ska inte ändra planen. Förhindra att en gammal förhandsgranskning används efter mallbyte. Hoppa över hela felaktiga eller tvetydiga filer. Verifiera att endast giltiga ändringar skrivs och att alla ändrade fält i en fil skrivs tillsammans.
- [x] **P11 – Regression och historik.** Utöka [malltesterna](../../src/Checks/TagFileNameChecks.cs) och kör berörda testgrupper samt hela sviten. Kontrollera import, namnbyte och kopiering med Ångra och Gör om. Läs tillbaka taggar, filnamn, index, spellistelänkar och ordning efter varje steg. Testa kollisioner, låsta filer och blandade giltiga och ogiltiga rader.
- [x] **P12 – Språk, UX och handböcker.** Prova alla berörda fönster på engelska, svenska och spanska, i ljust och mörkt tema, smala och breda fönster samt simulerad DPI-skalning. Kontrollera tangentbord, läsbarhet, rullning och klippning. Rätta fynd och testa om. Uppdatera [handboken](../Anvandarhandbok.md), [modulreferensen](../../src/MyLibrary_psd1.md) och de tre HTML-handböckerna. Följ [handboksskillen](../../.agents/skills/mylibrary-handbok/SKILL.md) och redovisa visuell bildkontroll per språk.

## Passlogg

| Pass | Klart eller pågående | Ändrade filer och beslut | Körda kontroller och resultat | Nästa konkreta steg |
|---|---|---|---|---|
| Planering | Klar | TaggFil.md och TaggFil-pass.md | Inga kodändringar | P01, kartlägg TRCK och TPOS |
| P01 | Klar | Scanner.ReadFile → ReadCell → SQLite → TagFileTargets. SetIndexedTags skriver via ReplaceTagFile och läser tillbaka. Albumartist, album och disk identifierar gruppen. Saknas album eller albumartist används katalogen med tillgängligt albumnamn och disk. Varje fils positiva totalantal har företräde vid konflikt. | Tillfällig MP3 och AIF gav 2/12 → 1/12, disk 2/3 även efter titeländring. | P02 |
| P02 | Klar | CellEdit.cs hanterar Track och Disc via TagLibSharp. | tags läste tillbaka nummer och totalantal för MP3 och AIF. | P03 |
| P03 | Klar | Scanner, Library, LinkRepair, Engine, LibraryList, PowerShell och språkresurser. Äldre rader skannas om en gång. | index, tags, search, main och SearchModule.ps1 i Windows PowerShell 5.1 och PowerShell 7.7. Numerisk sortering åt båda håll. | P04 |
| P04 | Klar | PrepareTrackWidths, TagFileTargets, TagToFile och TemplateEditor. Nr behåller sin egen bredd. | export kontrollerade 99/100, annat album, urval ur spellista, kopior, namnbyten och krockar. | P05 |
| P05 | Klar | NumberPattern, FileNameTemplate och FileToTag. Fasta siffror matchas utanför fångsten. | Matchningstabellen körd för båda fälten, inklusive intilliggande fält och tvetydighet. | P06 |
| P06 | Klar | TemplateEditor och TemplatePanel har meny för bredd, förval och eget mönster. | export kontrollerade äldre mallar och förhandsgranskning. | P07 |
| P07 | Klar | RegexTemplate och FileToTag. Matchning av hela namnet utan filändelse, tidsgräns 100 ms per matchning. | Numrerade och namngivna grupper, valfri grupp, dubblettmål, syntaxfel och tidsgräns. | P08 |
| P08 | Klar | RegexEditor, konvertering och visuell markering. | I WPF gav 201 - Toto - Africa.mp3 disk 2, spår 1, artist Toto och titel Africa. Mappmall med hakparenteser testad. | P09 |
| P09 | Klar | Settings.NamedTemplates med skilda import- och namngivningsmallar. | Spara, döp om och öppna testades i WPF. Sparade inställningar lästes tillbaka med gruppkopplingar och breddval. | P10 |
| P10 | Klar | TagFileNameWindow, CopyToFolderWindow och TagFileTargets. Förhandsvisning, fem filter och skydd mot delskrivning. | Filtren Ingen träff och Ändrade växlade utan att ändra planen. Ogiltigt år blockerade hela filen. 01 och 1 gav ingen ändring. | P11 |
| P11 | Klar | Program, TagFileNameChecks, WpfListChecks och SearchModule. | Checks --all godkänd. Efter kompletteringar kördes export, tags, index och search igen. Regeximport av 100 filer med tre fält, Ångra och Gör om godkända. | P12 |
| P12 | Klar | Språkresurser, kodkarta, modulreferens och handböcker. | Tre dialoger × tre språk × två teman × två storlekar med 100 och simulerade 150 procent. Visuellt granskade bilder sv 16/16, en 16/16 och es 16/16. Äldre kopieringsbild förklarad i bildtexten i varje språk. Edge kontrollerade källor och offlinefiler vid fyra bredder, bildförstoring, fokus och länkar. | Ingen release ingår. |
