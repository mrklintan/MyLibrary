# Implementeringsplan för batchredigeraren

**Status** 12 av 12 pass klara. P01–P12 verifierade.

[Funktionsbeskrivning och fönsterskiss](BatchEdit.md) · [Kodkarta](../Kodkarta.md) · [Testgrupper](../../.agents/skills/mylibrary-test/SKILL.md)

## Arbetssätt och återstart

- Följ projektets AGENTS.md. Läs specifikationen och senaste loggraden före varje pass. Arbeta med temporära musikfiler, separat SQLite och isolerad datamapp.
- Ta ett pass i taget. Varje pass avslutas med byggbar kod där kod ändrats, riktade kontroller, granskad diff och uppdaterad logg. För in språkresurser och tester i samma pass som funktionen. Följ upp kodkartan och handboken när beteendet ändras.
- Markera bara verifierade pass med [x]. Uppdatera antalet klara pass och nästa steg högst upp. Vid paus, lämna pågående pass öppet. Logga ändrade filer, beslut, utförda och återstående tester samt nästa konkreta åtgärd. Lämna aldrig en skrivning till en testfil halvfärdig.
- Återanvänd befintlig taggskrivning, historik och felhantering. Aktivera skrivning i användargränssnittet först när den kan ångras. Lösa filer och egna ramar kräver särskild kontroll av identitet och återställning.

## Etapp 1 · Inventera, läsa och beräkna

### P01 · Kartlägg befintliga funktioner och bekräfta format

- [x] Följ [listans meny](../../src/Shell/Workspace/LibraryWorkspace.Commands.cs), [kortkommandon](../../src/Shell/Tracks/ListShortcut.cs), [cellredigering](../../src/Shell/Workspace/LibraryWorkspace.CellEditor.cs), [CellEdit](../../src/Core/Data/CellEdit.cs) och [befintlig taggimport](../../src/Shell/Workspace/LibraryWorkspace.TagFileNames.cs). Identifiera var fält kräver en SQL-kolumn och var befintlig kod kan återanvändas.

**Klart när** en tabell i passloggen eller en länkad bilaga anger ramtyp, identitet, visning, tillåtna åtgärder, indexering och återställning. Prova ID3v2.3, ID3v2.4, ID3v1-reserv, TXXX, okända ramar och nummer med totalantal på testkopior. Kontrollera Ctrl+Shift+E mot befintliga och sparade genvägar. Dokumentera tekniska standardval från specifikationen.

### P02 · Läs hela urvalet

- [x] Samla sökvägar i listans ordning. Läs en gång per unik fil i bakgrunden och spara ursprungsvärden, ramidentitet och filversion för jämförelse. Sammanställ standardfält och unionen av egna samt övriga ramar. Ge stöd för förlopp och avbrott.

**Klart när** en MP3, en AIF och ett blandat urval ger rätt gemensamma, tomma och olika värden. Testa ett eget fält som bara finns i sista filen, EnergyLevel utan dubbelvisning, WAV, död länk, läsfel, dubbla sökvägar och avbrott utan kvarvarande filhandtag. Kör relevanta kontroller i `tags` och `media`.

### P03 · Beräkna åtgärder och status

- [x] Skapa en gemensam beräkning för status och senare skrivning. Hantera Ersätt, Lägg till före, Lägg till efter och Rensa tagg för respektive typ. Använd befintlig validering där den passar. Beräkningen ska kunna köras utan filskrivning.

**Klart när** tester i `tags` visar att avmarkerade fält, tom ersättning, orörd platshållare och redan korrekta värden ger noll ändringar. Kontrollera exakta mellanslag, flervärden, numeriska gränser och explicit rensning. Testa 128 filer med 98 ändrade, 28 oförändrade och 2 överhoppade. Ändringar i flera fält får inte dubbelräkna en fil.

**Flervärdestest i P03 och P04.** Kör samtliga exempel i [Flera värden i samma tagg](BatchEdit.md#flera-värden-i-samma-tagg). Kontrollera först beräkningen och sedan återläsning från MP3, AIF och SQLite. Kontrollera antal, ordning, exakt avgränsare och att inga tomma värden tillkommer. Testa även `AC/DC` som ett värde. I P06 ska Ångra återställa ursprungliga värden i rätt ordning.

## Etapp 2 · Skrivning och historik

### P04 · Standardfält och filskydd

- [x] Följ `SetIndexedTags` och `ReplaceTagFile` i [CellEdit.cs](../../src/Core/Data/CellEdit.cs). Knyt varje skrivning till versionen från P02. Skriv alla ändringar i en fil tillsammans, läs tillbaka och samordna med SQLite. Skydda mot ändringar från andra program.

**Klart när** `tags`, `index` och `files` verifierar flera fält per MP3 och AIF, bevarade totalantal, oförändrat ljud, orörda övriga ramar och korrekt index. Simulera låsning, extern ändring och databasfel. Verifiera att nästa fil behandlas och att fel inte lämnar fil och index i olika skick.

### P05 · Egna och övriga ID3-fält

- [x] Komplettera samma skrivväg för säkert redigerbara ramar som saknar indexkolumn. Stöd att skapa, ersätta, lägga till före eller efter och rensa egen texttagg. Håll isär saknad ram, tom ram och flera värden. Bevara ramens ursprungliga beskrivning när den redan finns.

**Klart när** `tags` läser tillbaka ändringarna efter stängning och återöppning. Testa samma namn på standardfält och TXXX, flera TXXX, familjen EnergyLevel, bilder och privata ramar. Verifiera att endast avsedda ramar ändras och att indexets filversion uppdateras även vid enbart egna taggar.

### P06 · Ett beständigt ångersteg

- [x] Följ [UndoHistory](../../src/Core/Undo/UndoHistory.cs), [LibraryUndo](../../src/Core/Undo/LibraryUndo.cs) och [arbetsytans historik](../../src/Shell/Workspace/LibraryWorkspace.Undo.cs). Spara före- och eftervärden inklusive information om en ram saknades. Bevara stöd för äldre historik. Registrera bara lyckade ändringar.

**Klart när** `tags` och `files` visar att Ctrl+Z och Ctrl+Y återställer hela körningen efter omstart. Testa standardfält och egna ramar samtidigt, skapande och rensning, delfel och externa ändringar. En körning utan ändringar ska lämna både Ångra och Gör om orörda.

## Etapp 3 · Fönster och användarflöde

### P07 · Öppna redigeraren och bevara cellredigering

- [x] Ge batchredigeraren ett eget kommando i [LibraryListViewModel](../../src/Shell/Tracks/LibraryListViewModel.cs). Ersätt bara menyplatsen för `Shortcut.Edit`. Koppla Redigera…, Ctrl+Shift+E och ribbon till samma urval och öppningsmetod. Behåll gamla Edit-id:t för cellredigering. Öppna ett maximerbart fönster med inläsning från P02.

**Klart när** `main` och `export` visar rätt menyordning, ett enda menyval, korrekt högerklicksurval och samma beteende för en och flera filer. Testa F2, långtryck, Tab, egna kortkommandon, tomt urval och avbrott under inläsning. Kontrollera återöppning och sparad fönsterstorlek.

### P08 · Sorterad lista, sökning och radkontroller

- [x] Bygg skissen i [BatchEdit.md](BatchEdit.md). Använd en vertikalt rullbar lista med kryssruta, taggnamn, åtgärd och värde. Visa gemensamt värde, tomt fält eller kursiv, temaanpassad platshållare. Anslut P03 till statusraden. Behåll urval vid sökning och rullning.

**Klart när** WPF-tester visar korrekt fokus, inaktiva kontroller vid avmarkering, bara två alternativ för tal och ett tomt inaktivt textfält vid Rensa tagg. Byt åtgärd flera gånger. Verifiera att platshållaren aldrig blir ett värde och att listans återanvändning av rader inte flyttar val till andra taggar.

### P09 · Lägg till tagg, återställ och validera

- [x] Koppla **+ Lägg till tagg** till namn och värde för TXXX. Markera den nya raden, gör den synlig och validera namn, konflikter och värden. Koppla Återställ till hela utkastet inklusive dolda val. Avbryt ska lämna filerna orörda.

**Klart när** en ny tagg går att skapa, ändra och ångra i utkastet utan att skriva till fil. Kontrollera tomt namn, dubbelt namn, eget fält som saknas i vissa filer, fel på dold rad samt sökning följd av Återställ. Kontrollera status och filernas kontrollsummor.

### P10 · Skriv taggar från fönstret

- [x] Koppla Skriv taggar och Ctrl+Enter till samma validerade beräkning och skrivväg. Hantera förlopp, samtidiga skanningar, delfel och slutstatus. Uppdatera listan efter commit och bevara markering. Ingen extra förhandsgranskning införs.

**Klart när** ett WPF-test väljer Genre, skriver House och verifierar musikfiler, index, sökning och ett ångersteg. Upprepa med egna taggar och flera åtgärder samtidigt. Prova ett sökfilter som döljer ett aktivt fält. Testa ett helt oförändrat urval och ett blandat urval med fel. Kontrollera att samma effekt visas i statusraden och på disk för oförändrade förutsättningar.

## Etapp 4 · Slutkontroll och dokumentation

### P11 · Regression, kapacitet och UX

- [x] Kör berörda grupper och därefter hela Checks-sviten med `dotnet run --project src/Checks/Checks.csproj -- --all`. Vid ändrad delad SQL eller ändrat modulkontrakt körs även SearchModule.ps1 i båda PowerShell-värdarna. Rätta fynd och testa om berörda flöden.

**Klart när** en fil, flera filer och ett stort temporärt urval har provats. Dokumentera antal och svarstider för inläsning, sökning och avbrott. Verifiera engelska, svenska och spanska i ljust och mörkt tema, smalt och brett fönster, maximering, tangentbord och simulerad DPI-skalning. Kontrollera att status, rensning och platshållare är begripliga och att inga kontroller klipps.

### P12 · Handböcker och avslut

- [x] Slutför [detaljerad handbok](../Anvandarhandbok.md), kodkarta och språkens HTML-källor. Förklara skillnaden mellan F2 och Redigera…, hur dolda taggval fungerar, de fyra åtgärderna, egna taggar, status och ångra. Äldre menybilder med Redigera och F2 behöver särskild kontroll.

**Klart när** [handboksskillen](../../.agents/skills/mylibrary-handbok/SKILL.md) följts för alla språk, källor och fristående HTML-filer kontrollerats samt bildgranskning redovisats per språk. Kontrollera diffen, dokumentera återstående begränsningar och uppdatera passloggen. Ingen publicering eller release ingår.

## Passlogg

| Pass | Status | Ändrade filer och beslut | Kontroller och resultat | Nästa konkreta steg |
|---|---|---|---|---|
| Planering | Klar | BatchEdit.md och BatchEdit-pass.md | Inga programändringar | P01, kartlägg ID3-ramar, kortkommandon och historik |
| P01 | Klar | [Ramkarta och beslut](BatchEdit-ID3.md), BatchTagChecks.cs och Program.cs | tags godkänd, formatprov och genvägskontroll | P02, läs urvalet i bakgrunden |
| P02 | Klar | [BatchTags.cs](../../src/Core/Data/BatchTags.cs) och BatchTagChecks.cs. TagTypesOnDisk skiljer verklig ID3v2 från den som TagLibSharp kan skapa i minnet vid läsning av ID3v1. | tags och media godkända. Dubbletter, egna fält, fel, avbrott och exklusiv återöppning provade. | P03, beräkna åtgärder och status |
| P03 | Klar | [BatchTagPlan.cs](../../src/Core/Data/BatchTagPlan.cs), BatchTagChecks.cs och kodkartan. Tom eller orörd inmatning lämnas utan ändring. Rensning är explicit. | tags och media godkända. Alla flervärdesexempel, talgränser, dubblettskydd och 128 beräknade filrader med 98 ändrade, 28 oförändrade och 2 överhoppade. | P04, säkra skrivning av standardfält mot filversion och index |
| P04 | Klar | BatchTagWrite, CellEdit och BatchWriteChecks. Gemensamt filbyte, återläsning och indexering. ID3v2.3 uppgraderas till 2.4 vid bokstavligt snedstreck i listvärde. | tags, index och files godkända. MP3/AIF, ljuddata, flervärden, lås, extern ändring och SQLite-rollback. | P05, egna ramar |
| P05 | Klar | BatchTags, BatchTagPlan och BatchTagWrite. TXXX samt entydiga TPUB, TCOP, TIT1, TIT3, TSRC, TPE4 och TEXT. | tags godkänd. Skapa, ändra och rensa egen Artist, APIC, PRIV, dubbletter och indexstämpel. | P06, beständig historik |
| P06 | Klar | BatchTagWrite, UndoHistory och LibraryUndo. Valda ramar lagras per fil. Historik och index skrivs i samma transaktion. | tags och files godkända. Ångra och Gör om efter omstart, delfel, externa ändringar och tom körning. | P07, meny och inläsning |
| P07 | Klar | ListShortcut, LibraryListViewModel, Workspace, ShellWindow och BatchEditWindow. Genvägsprioritet och sparad storlek. | main, export och tags godkända. Ny meny över skrivskyddad cell, 100 markerade filer, maximering och F2. | P08, fältrader |
| P08 | Klar | BatchEditWindow.Rows med sortering, sökning, status, inaktiva kontroller och skilda utkast per åtgärd. | export godkänd. Fokus, platshållare, rensning, avmarkering och talfält verifierade i WPF. | P09, egna taggar och återställning |
| P09 | Klar | BatchEditWindow.Custom, validering och återställning av utkast. Återanvänder fälten för att undvika fel under WPF-animation. | export godkänd. Dolda talfel, tomma och reserverade namn, återställning och oförändrade filhashar. | P10, skriv från fönstret |
| P10 | Klar | BatchEditWindow, LibraryWorkspace.TagFileNames, UiLabels och språkresurser. Skriv taggar och Ctrl+Enter använder samma beräkning. | export och tags godkända. 100 filer, Genre, dolt TXXX, index, sökning, markering och Ångra. | P11, regression och UX |
| P11 | Klar | BatchTagChecks och TagFileNameChecks. 512 temporära MP3 på 1 710 ms, avbrott efter 10 på 0,10 ms, sökning i 100-filsurval på 4,27 ms. | Hela Checks --all godkänd. 24 WPF-layouter, en och flera filer, språk, teman, maximering, tangentbordsfokus och simulerad skalning 100–200 %. | P12, handböcker och slutkontroll |
| P12 | Klar | Detaljerad handbok, kodkarta, HTML-källor och offlinefiler. Befintliga bilder återanvända, äldre meny med F2 och äldre menyflik förklarade. | Visuellt granskade sv 16/16, en 16/16, es 16/16 inklusive två gemensamma Camelot-bilder. Edge 24 kombinationer med två bredder, båda teman (ljust simulerat), avkodning, meny, ankare, zoom, stängning och fokus. | Plan avslutad. Lokal release enligt separat uppdrag. |
