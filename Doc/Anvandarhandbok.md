# Användarhandbok för MyLibrary

## Visa och dölja bibliotek

Mappikonen visar ett fysiskt bibliotek, länksymbolen ett virtuellt bibliotek och ♫ en spellista. Högerklicka på ett bibliotek på översta nivån och välj **Dölj bibliotek**. Välj **Visa → Dolda bibliotek** och klicka på namnet för att visa det igen. Valet sparas mellan starter.

Hela grenen försvinner ur trädet. I **Alla bibliotek** visas fortfarande filer som hör till en annan synlig fysisk rot. Virtuella bibliotek och spellistor behåller sina länkar. Skanning och filer på disken påverkas inte.

## Lägg till din första musikmapp

1. Starta `MyLibrary.exe` i releasemappen och välj **Bibliotek → Lägg till mapp**.
2. Välj mappen som innehåller din musik, exempelvis en musikmapp i Dropbox. MyLibrary läser ID3-taggar från filer med ändelsen **.mp3** eller **.aif** och går igenom undermapparna. WAV-filer tas också med. Titel hämtas från filnamnet utan filändelse. Filnamn och sökväg kan redigeras för WAV.
3. Välj en mapp i trädet till vänster. Till höger visas filerna. Sökrutan, **Inkludera undermappar** och antalet träffar ligger ovanför listan, och aktiva sökvillkor visas på raden under sökrutan. **Inkludera undermappar** är förvalt. Avmarkera rutan för att visa enbart filerna direkt i mappen.

Du kan lägga till flera biblioteksmappar. Välj **Alla Bibliotek** för att söka över dem alla. Nästa gång du startar programmet öppnas det sparade biblioteket.

Ersätt hela innehållet i programmappen vid uppdatering. Biblioteket och inställningarna i `%LOCALAPPDATA%\MyLibrary` ligger kvar, så du behöver inte lägga till musikmapparna igen.

### Huvudfönstret

Huvudfönstret har Fluent-utseende och följer valt ljust eller mörkt tema, även i titelraden. Uppifrån och ned innehåller det:

- **Menyfliksområdet** med flikarna **Bibliotek**, **Avancerad sökning** och **Visa**.
- **Sökraden** med snabbsökningen, **Inkludera undermappar** och antalet filer, exempelvis **1 fil** eller **12 filer**. Raden under visar aktiva sökvillkor och döljs när det inte finns några.
- **Dockade paneler.** **Bibliotek** innehåller biblioteksträdet, **Musikbibliotek** innehåller fillistan och **Spelare** innehåller förhandslyssningen. Panelerna kan flyttas, frigöras och fällas in. Se [Anpassa arbetsytan](#anpassa-arbetsytan).
- **Statusraden** visar **Klar** i viloläge, och vid skanning eller sparande även förlopp. En lång statustext kortas med … och visas i sin helhet när du håller pekaren över den.

Alla fönster, dialoger, högerklicksmenyer och verktygstips följer samma tema. I MyLibrarys egna underfönster kan du klicka på **Maximera** i titelraden. Klicka på samma knapp igen för att återställa fönstrets storlek.

**Rulla i sidled.** Håll pekaren över mappträdet i **Bibliotek** eller låtlistan i **Musikbibliotek**. Använd musens sidrullning eller svep i sidled med två fingrar på en styrplatta som skickar horisontella hjulhändelser. Med ett vanligt mushjul kan du hålla ned **Skift** och rulla nedåt för att gå åt höger eller uppåt för att gå åt vänster. Panelen behöver ha innehåll som är bredare än visningsytan.

Håll pekaren över en cell med avkortad text för att läsa hela värdet. När kolumnen är tillräckligt bred behövs inget verktygstips.

**Storlek** visas i B, kB eller MB (1 kB = 1 024 byte). **Längd** visar sekunder för korta klipp, minuter och sekunder för låtar, och timmar vid behov, exempelvis 6:03 eller 1:03:02. Båda listorna sorterar efter byte respektive hela sekunder. Speltiden fylls i för äldre bibliotek vid nästa skanning. Välj **Skanna nu** om bakgrundsskanning är av.

## Hitta musik

När många sökvillkor är aktiva kan du rulla i regeltexten ovanför träffarna. Träfflistan har en egen rullning.

**Snabbsökningen** söker samtidigt i filnamn, artist, titel och album inom den valda vyn. Alla sökord ska förekomma, men de kan stå i olika fält och i valfri ordning. Sök exempelvis på `Bob & Alice` för att även hitta artisten `Alice feat. Bob`. Sökningen hanterar fristående `feat`, `feat.`, `featuring`, `ft`, `ft.`, `x` och `&`. Listan visar stavningen från filens taggar.

Sätt dubbla citattecken runt en fras, exempelvis `"2 Unlimited"`. I snabbsökning och **Innehåller** måste frasen stå sammanhängande inom ett och samma fält. Lägg till fria ord utanför citattecknen för att kombinera villkoren.

**Avancerad sökning** låter dig kombinera villkor. Så här hittar du låtar från 2026 med ”natt” i titeln.

1. Öppna fliken **Avancerad sökning**. Gruppen **Sökvillkor** har fälten **Villkor**, **Fält**, **Jämförelse** och **Värde**. Välj fältet **År** och jämförelsen **Är exakt**, skriv `2026` i **Värde** och välj **Lägg till**. Tryck Enter i **Värde** för att lägga till på samma sätt.
2. Välj **Och**, **Titel**, **Innehåller**, skriv `natt` och välj **Lägg till** igen. Raden under sökrutan visar hur villkoren kombineras.
3. Använd **Ångra steg** för att ta tillbaka senaste villkoret till inmatningsfälten. **Rensa** tar bort alla avancerade steg. Töm även snabbsökrutan för att åter visa hela mappurvalet.

Du kan välja **Alla vanliga** eller ett enskilt fält, exempelvis **Kommentar**, **Genre** eller **BPM**. **Börjar med** matchar början av fältet. Varje **Och** eller **Eller** kombinerar nästa steg med hela uttrycket hittills. En ifylld snabbsökning läggs till sist med **Och**.

**Uteslut träffar.** Välj **Inte** under **Villkor** för att ta bort alla träffar som matchar det nya steget. Efter två steg med **Eller** gäller uteslutningen båda grupperna. Som första steg utgår **Inte** från hela mappurvalet. Exempelvis utesluter **Inte → Artist → Börjar med → DJ** alla artistnamn som börjar med DJ.

För textfält kan du också välja **Innehåller inte** under **Jämförelse**, exempelvis **Och → Titel → Innehåller inte → Remix**. Hela sökvärdet bedöms tillsammans, även om det består av flera ord eller en citerad fras. Välj ett av de två sätten att utesluta träffar. **Inte** och **Innehåller inte** i samma steg tar ut varandra.

### Hitta filer efter plats, storlek eller datum

Välj **Fält** först. Listan **Jämförelse** anpassas till fältet. Du kan kombinera exempelvis **Storlek → Större än → 10 MB** med **Och → Ändrad → Nyare än → 2026-01-31**. Du får filer över 10 MB som ändrats från och med 1 februari. Använd två villkor med **Och** för ett intervall.

| Fält | Vad du kan skriva |
|---|---|
| Sökväg | Hela sökvägen inklusive filnamn eller en del, exempelvis `\DJ\House\`. Välj **Börjar med** för en viss mapp. Skiljetecken räknas och stora och små bokstäver behandlas lika. |
| Storlek | Exempelvis 10,5 MB, 500 kB, 1 GB eller 4096 B. Utan enhet gäller MB. Enheterna följer listan med 1 024 byte per kB och 1 024 kB per MB. **Är exakt** jämför byte. Listan kan visa ett avrundat värde. |
| Längd | Skriv 210 eller 3:30 för tre och en halv minut, eller 1:02:30 för en längre inspelning. Okänd längd räknas inte som noll. |
| Skapad, Ändrad | Välj **Kalender** eller skriv datum som 2026-01-31. **Är exakt** tar med hela dagen i lokal tid. **Äldre än** och **Nyare än** utesluter den dagen. |
| År, Spårnummer, BPM, Energi | Välj **Större än** eller **Mindre än** för tal. Tomma fält utelämnas vid dessa jämförelser. Befintliga textjämförelser finns kvar. |
| Läsfel | Sök efter text i felmeddelandet. |

## Spara en sökning

Välj **Avancerad sökning → Spara** för att spara de aktuella träffarna. Vald mapp, **Inkludera undermappar**, snabbsökningen och de tillagda sökstegen ingår. Resultatet öppnas under **Alla Bibliotek** som **Sök ÅÅÅÅ-MM-DD**. Flera sökningar samma dag får ett löpnummer.

## Genre Cleanup

Öppna **Bibliotek → Genre Cleanup…**. Fönstret öppnas maximerat och räknar genrer i den valda källans läsbara MP3- och AIF-filer. Välj **Källa** i fönstret eller högerklicka på en mapp eller ett bibliotek i trädet och välj **Genre Cleanup…** för att förvälja källan. Även undermappar ingår. Varje låt räknas en gång per genre. Skriv i **Filtrera källgenrer** för att visa genrer som innehåller texten, oavsett stora och små bokstäver. Töm fältet för att visa alla igen. I listan **Målgenre** visas genrerna i svensk alfabetisk ordning med låtantalet högerställt inom parentes. Du kan också skriva en egen målgenre. Om två genrer bara skiljer sig genom yttre blanksteg föreslås stavningen utan blankstegen även om den har färre låtar. Vid förhandsgranskning kontrolleras filerna för de valda genrerna. Om en fil saknas eller har bytt genre uppdateras listan och en dialog visar berörda sökvägar. Tryck Enter för att stänga dialogen med OK.

**Visa med citat** är på när fönstret öppnas. Varje genrenamn visas inom citattecken i källistan och i kolumnerna **Genre före** och **Genre efter**. Exempelvis visar `" Bassline " (1) → "Bassline" (14)` att en låt har blanksteg både före och efter genren. Du kan växla visningen med låturvalet och förhandsvisningen kvar.

1. Välj en källgenre. Listan visar förslag först, med antalet låtar i båda genrerna. Exempelvis kan **Hosue (2) → House (190)** föreslås för ett bokstavsbyte. Du kan också markera flera källgenrer med Ctrl eller Skift.
2. Bläddra i källistan med **pil upp/ned**. Tryck **Enter** eller dubbelklicka på en genre för att förhandsgranska. Fokus stannar i källistan. En ny piltryckning tömmer förhandsvisningen och inaktiverar **Verkställ**. Du kan också välja eller skriva en **Målgenre** och klicka på **Förhandsgranska**. Listan visar artist, titel, gammal och ny genre samt sökväg för varje berörd låt. Om en låt redan har målgenren behålls den en gång. Låtens övriga genrer följer med.
3. Tryck **Enter** eller klicka på **Verkställ** för att spara de förhandsgranskade ändringarna. Efter **Verkställ** återgår fokus till samma radnummer i den uppdaterade genrelistan. Om raden försvunnit längst ned markeras sista kvarvarande genre. Om du ändrar urval eller målgenre krävs en ny förhandsgranskning. Förloppsindikatorn följer skrivningen. **Avbryt** stoppar efter den pågående filen. Redan sparade ändringar kan ångras. Om en genre ändrats efter förhandsvisningen rapporteras filen som ett fel.
4. Varje **Verkställ** blir ett steg i ångerhistoriken. Ångra det med **Ctrl+Z** i huvudfönstret eller i **Ångerhistorik**, se [Ångra och gör om](#ångra-och-gör-om). Ångringen återställer genrefältet och bevarar senare ändringar i andra taggfält.

## Organisera musik i egna bibliotek

1. Högerklicka på **Alla Bibliotek** och välj **Nytt bibliotek…**. Samma kommando finns på menyfliken **Bibliotek**.
2. Högerklicka på ditt bibliotek och välj **Ny mapp…**. Det fungerar även i en sparad sökning och i dess undermappar. Om du exempelvis sparat sökningen **Pump up the jam** kan du skapa en mapp direkt i den, dra **Single and EP** till ett annat virtuellt bibliotek eller släppa den på **Alla Bibliotek** för att göra den fristående.
3. Klicka på en fil i högra listan. Använd **Ctrl+klick** för att välja fler enskilda filer eller **Skift+klick** för att välja ett intervall. Släpp tangenten och dra från någon av de markerade raderna till biblioteket eller en av dess mappar. En accentfärgad markering visar en giltig målmapp under dragningen. Varje fil får en länk och kan ingå i flera mappar. Samma fil visas en gång per mapp.
4. Dra en egen mapp, ett eget bibliotek eller namnet på ett sparat sök- eller dublettresultat till en annan egen mapp eller ett annat eget bibliotek. Hela grenen följer med. För att göra den till ett fristående bibliotek igen, dra namnet tillbaka till **Alla Bibliotek**. Håll pekaren över en trädnod för att fälla ut den. Musikfilernas sökvägar på disken är desamma.
5. Klicka på en mapp för att se länkarna. **Inkludera undermappar** tar också med låtar längre ned i trädet. För att ta bort en enskild länk, öppna mappen där den lagts till, högerklicka på låten och välj **Ta bort fillänk från denna mapp**.

**Ta bort mapp…** tar bort en tom egen mapp direkt. Finns det fillänkar får du en bekräftelsefråga. Finns det undermappar varnar frågan uttryckligen för att hela grenen tas bort. På biblioteksroten heter kommandot **Ta bort bibliotek…**. Själva musikfilerna finns kvar. Tidigare sparade vanliga sökningar blir automatiskt redigerbara bibliotek nästa gång du öppnar appen. Vid en namnkrock i samma mapp får det tillkommande namnet ett löpnummer.

### Exportera ett virtuellt bibliotek

Högerklicka på ett eget bibliotek, en egen undermapp eller roten till en sparad sökning eller ett dublettresultat. Välj **Exportera**. Exporten omfattar hela det valda innehållet inklusive undermappar, oberoende av huvudlistans tillfälliga sökfilter och synliga kolumner. En sökväg som förekommer i flera undermappar exporteras en gång.

- **M3U-spellista…** sparar en UTF-8-spellista med fullständiga sökvägar till de tillgängliga musikfilerna. När exporten är klar får du frågan om du vill öppna spellistan i QuickPlay. Välj **Ja** för att öppna den eller **Nej** för att bara spara filen.
- **CSV med taggar…** sparar indexerade taggar, filnamn, sökväg, storlek i byte och längd i sekunder. Den använder Windows listavgränsare och UTF-8 med BOM. Döda länkar följer med och känns igen i kolumnen Läsfel.
- **Kopiera till mapp…** öppnar ett fönster där du väljer **Målmapp** med **Bläddra…** och klickar på **Kopiera**. Som standard får kopiorna originalnamnen direkt i målmappen. Vid namnkrock får nästa kopia ett nummer, exempelvis **Låt (2).mp3**. Befintliga filer skyddas även om du exporterar till samma mål igen. Om originalfilen redan ligger direkt i målmappen hoppas den över. Originalfilerna, taggarna och biblioteket ändras aldrig. I ett lågt fönster kan du rulla bland inställningarna ovanför filerna medan förhandsgranskningen ligger kvar.

#### Döp om kopiorna

Markera **Döp om filer** för att namnge kopiorna efter en mall. Rutan är avmarkerad varje gång fönstret öppnas; den senast använda mallen förväljs när du markerar den. Mallen byggs av fält och fri text under **Filnamn och undermappar**. **Lägg till fält** infogar ett fält där markören står, och ett fält tas bort med × eller Backspace. Flytta ett fält genom att dra det till en ny plats, eller markera det och tryck **Ctrl+Vänsterpil**/**Ctrl+Högerpil**. Fälten är **Nr** (radens plats i listan, utfylld med nollor efter antalet rader), **Artist**, **Titel**, **Album**, **Albumartist**, **År**, **Genre**, **Spårnummer**, **Kompositör**, **BPM**, **Key**, **Energi**, **Filnamn** (originalets namn utan ändelse) och **Spellista**. Standardmallen är Nr - Artist - Titel, och filändelsen behålls alltid.

Ett `\` i mallen skapar en undermapp under målmappen. Spellista\Nr - Artist - Titel lägger exempelvis låtarna i `D:\Export\Slut\01 - Artist - Titel.mp3`, och Album\Nr - Artist - Titel lägger varje låt i en mapp med albumets namn. Mappar skapas först vid kopieringen. Ett `\` eller `/` inne i en tagg skapar ingen mapp utan ersätts med `_`.

Förhandsvisningen visar originalnamn, ny sökväg och en anmärkning för varje fil, även när **Döp om filer** är av. Saknas en tagg utelämnas fältet och dess avskiljare, och anmärkningen säger det. Blir namnet tomt används originalnamnet. Otillåtna tecken ersätts och för långa namn kortas. En fil hoppas över om en undermapp skulle bli tom, till exempel när Album saknas. En ogiltig mall eller målmapp förklaras under fältet och gör **Kopiera** inaktiv.

En M3U-fil pekar på originalen. Välj **Kopiera till mapp…** om själva musiken ska följa med till exempelvis ett USB-minne. Kopierar du samma bibliotek till samma mål igen kan det bli ytterligare numrerade kopior. En ny eller tom målmapp ger en enda uppsättning.

Vid namnkrock visar sammanfattningen hur många kopior som fått nya namn. Loggen visar källfil och faktiskt mål för varje sådan kopia. Samma sak gäller när du gör om en kopiering. Välj **Ja** för att öppna loggen i Anteckningar.

Statusraden visar antalet exporterade filer. Om filer hoppas över vid spellistexport eller kopiering visas också antalet och den första berörda sökvägen. Alla överhoppade filer skrivs då med orsak till en loggfil i mappen `Loggar` bredvid `settings.json`, och du får frågan om loggen ska öppnas i Anteckningar.

### Reparera en död fillänk

När skannern upptäcker att en länkad fil har försvunnit visas **[Död länk]** före filnamnet i dina egna virtuella bibliotek. Raden behåller de senast indexerade taggarna. Ett namnbyte via **Döp om…** eller cellen **Filnamn** uppdaterar länkarna direkt. Vid namnbyte i Utforskaren kan den gamla sökvägen behöva repareras efter skanning. Om filen åter indexeras på sin gamla sökväg fungerar länken igen.

1. Dubbelklicka på den saknade filen eller högerklicka på biblioteket och välj **Reparera döda länkar…**. Fönstret omfattar också bibliotekets undermappar.
2. Välj den döda länken och det fysiska bibliotek där du vill leta. Välj **Artist + Titel**, **Titel + Album** eller kryssa i egna fält. Alla valda fält måste innehålla värden och matcha.
3. Välj **Förhandsgranska**. En ensam träff är förmarkerad. Vid flera träffar använder du **mellanslag** för att markera de filer du vill länka.
4. Välj **Reparera markerade**. Ersättarna länkas till den mapp som ägde länken. Du kan sedan fortsätta med nästa döda länk. En fil som redan finns i mappen får bara en länk.


## Lyssna i huvudfönstret

Markera en låt och tryck **mellanslag** för att spela från början. Tryck igen för att pausa eller fortsätta. Markera en annan låt och tryck mellanslag för att byta. Spelaren ligger i panelen **Spelare**. Den har två runda ikonknappar, ▷ **Spela/Pausa** och □ **Stopp**, följda av vågformen. Under uppspelning visar den första knappen en pausikon. Verktygstipsen visar **Spela (Mellanslag)**, **Pausa (Mellanslag)** och **Stoppa och ta bort låten**. Utan laddad låt visar vågformsytan *Ingen låt vald*. I en smal, hög panel ligger knapparna ovanför vågformen. Klicka i vågformen för att hoppa. **Stopp** stoppar uppspelningen och tar bort låten ur spelaren. **Vänster-** och **högerpil** spolar 15 sekunder bakåt respektive framåt när en låt är laddad, men stannar vid låtens början och slut. Det gäller även i låtlistan, där pilarna då spolar i stället för att flytta markeringen till cellen bredvid. Aktuell cell ändras inte, så **F2** och **Tab** redigerar samma celler som tidigare. När du skriver i ett sökfält, redigerar en cell, använder en rullgardinslista, en meny eller menyfliksområdet eller står i mappträdet används mellanslag och pilarna som vanligt.

## Skapa, spara och redigera ett DJ-set

Högerklicka på startlåten och välj **Skapa DJ set**. Fönstret öppnar det virtuella bibliotek eller den fysiska rotmapp du kom från. Från **Alla** används den mest specifika rotmappen för startlåten. Öppna biblioteksvalet och fäll ut eller ihop grenar med plus och minus. Klicka på ett namn för att välja biblioteket med alla dess underbibliotek. Med tangentbordet använder du piltangenterna och bekräftar med Enter.

Den sista låten i spellistan styr förslagen. Som förval får nästa låt avvika högst fyra procent i BPM, matcha någon av de fem Basic-stilarna och ligga inom ett energisteg från baslåten. Startlåtens genrer visas som valda knappar. Klicka på × för att ta bort en genre eller välj en genre i rullistan för att lägga till den direkt. Utan valda genrer söker du bland alla. **Halv/dubbel tid** låter exempelvis 70 och 140 BPM matcha. Under **Mix-stil** kan du välja en grupp eller enskilda stilar och se vilka tonarter varje stil leder till. BPM-reglaget har stegen ±2, ±4, ±6, ±8, ±16 och ±50 %. Ett eget energival gäller tills du väljer **Följ baslåten** med **±1** (förval), **±2** eller **±3**. Energi visar **Alla** när alla tio nivåer är valda.

Skriv i genrerutan, till exempel *house*, och välj **Lägg till alla träffar** överst i listan för att lägga till alla genrer som matchar. Redan valda genrer behålls och ingen genre läggs till två gånger.

Låtar som saknar BPM, tonart eller energi visas inte som förval. Kryssa i **Utan BPM** på filterraden, **Ta med låtar utan key** under **Mix-stil** eller **Ta med låtar utan energi** under **Energi** för att ta med dem. Varje ruta gäller bara sitt eget fält. En låt som saknar flera värden kräver alla motsvarande rutor, och kända värden måste fortfarande klara filtren. Knapparna märks **+ utan key** och **+ utan energi** när rutan är på. Där en skillnad inte går att räkna visas **–**. Statusraden visar hur många träffar som utesluts för att de saknar värden och om baslåten saknar ett värde som inte jämförs. Saknar baslåten BPM eller key visas inga träffar förrän du slår på motsvarande ruta.

Markera en träff eller en låt i setlistan och tryck **mellanslag** för att lyssna. En träff spelas från 30 procent in i låten. Tryck igen för att pausa eller klicka i vågformen för att hoppa. Markerar du en låt i spellistan visas den i spelaren, och **Play** startar den från början även om en träff spelas. Den sista låten styr fortfarande förslagen. Spelaren har samma knappar och piltangenter som i huvudfönstret. Spelarstatusen längst till vänster i musiklistan, sökresultatet och spellistan visar en animerad 4-stapels-EQ i accentfärg på den laddade låten. Staplarna rör sig vid uppspelning, står still vid paus och syns inte på andra rader. Kolumnen **Key** sorteras i Camelot-ordning 1A, 1B, 2A, 2B … 12A, 12B, även när taggen är skriven utan inledande nolla; lagrade värden ändras inte. Spelaren använder Windows standardljudenhet. Vill du använda en annan utgång kan du högerklicka i vågformen före programmets första förhandslyssning. Stäng fönstret för att stoppa dess spelare.

Välj **Lägg till**, dubbelklicka eller tryck **Enter** för att lägga träffen sist. Dra handtaget i spellistans vänsterkant för att ändra ordningen. Klicka på papperskorgen för att ta bort en låt. Antal låtar och sammanlagd speltid visas under listan.

Skriv ett namn under spellistan och välj **Spara spellista**. Listan visas med **♫** i biblioteksträdet. Kolumnen **#** visar varje låts position i setet. Klicka på rubriken för att sortera stigande eller fallande. Filtrering i huvudfönstret behåller låtarnas ursprungliga nummer. Högerklicka där och välj **Redigera spellista** för att fortsätta med hela setet i sparad ordning. **Spara spellista** uppdaterar samma lista. Högerklicka på den sparade listan och använd **Exportera** för M3U, CSV eller kopiering till mapp. M3U och CSV följer den sparade låtordningen även om du sorterat om huvudlistans visning.

## Hitta dubletter

När du granskar en grupp finns **Lyssna** och **Sök och markera…** bredvid den valda filens sökväg.

1. Välj **Bibliotek → Sök dubletter…**. Välj **Alla bibliotek**, ett bibliotek eller en mapp. Du kan också högerklicka på en fysisk eller virtuell mapp i trädet och välja **Sök dubletter…**. Guiden öppnas med mappen förvald och söker även i dess undermappar. Varje fil hör till den närmaste registrerade roten. Om både Dropbox och Dropbox\Musik 2026 är bibliotek söker valet Dropbox i sina egna mappar och hoppar över biblioteket Musik 2026. **Alla bibliotek** jämför även filer över biblioteksgränser.
2. Välj exempelvis **Artist** och **Titel**, eller välj **Filstorlek** som enda fält. Minst två olika ID3-fält eller ett filfält krävs. Alla valda fält ska ha värden och matcha. Filstorlek jämförs i byte och datum per lokal kalenderdag. **Längd** jämför hela sekunder och hoppar över okänd längd. **Mappsökväg** jämför mappen utan filnamnet. Kombinera gärna med Artist och Titel. **Läsfel** jämför felmeddelanden.
3. Välj **Nästa** för att granska fälten och sedan **Sök**. **Tillbaka** återgår till fältvalet. **Nästa** är inaktiv tills fältvalet är giltigt. Öppna **Dublett sök ÅÅÅÅ-MM-DD**. Filer med samma nummer i kolumnen **Dublettgrupp** hör ihop. Lika storlek kan ge träff även för olika inspelningar.

När en dublettsökning eller en avancerad sökning sparas visar statusraden **Sparar sökresultat …**. Du kan fortsätta använda huvudfönstret under tiden. När resultatet är klart väljs den virtuella mappen i trädet.

Högerklicka på dublettmappen och välj **Öppna dubletter…** för att se grupperna tillsammans. Du kan också dubbelklicka på ett gruppnummer för att börja vid just den gruppen. Högerklicka på en kolumnrubrik för att välja synliga kolumner. Här finns huvudlistans fält samt Markering, Skapad och Ändrad. Klicka på en rubrik för att sortera kopiorna inom varje grupp. Fönstret återställer sitt läge, sin storlek samt kolumnernas bredd och ordning. Knapparna längst ned, **Lyssna**, **Sök och markera…**, **Ångra markering**, **Till papperskorgen…** och **Stäng**, motsvarar tangenterna nedan. Kolumnen **Markering** visar **● Markerad** för röda filer. Knappen **Till papperskorgen** visar antalet markerade filer.

| Tangent i fillistan | Åtgärd |
| --- | --- |
| Enter | Lyssna i Windows standardspelare. |
| Mellanslag | Växla röd markering på vald fil. |
| + eller − | Sök för att lägga till respektive ta bort markeringar. |
| Ctrl+Z | Ångra senaste markeringen eller hela senaste sökomgången. |
| Delete | Flytta de röda filerna till papperskorgen efter bekräftelse. Utan röda markeringar gäller kommandot vald fil. |

I **Sök och markera…** kan du även välja fälten från avancerad sökning, inklusive **Sökväg**, **Storlek**, **Längd**, **Skapad**, **Ändrad** och **Läsfel**. Sök på värdet som det visas i kolumnen. Fältval och Regex-inställning följer med till nästa sökning. För att markera flera sökvägar i omgångar, tryck **+**, klistra in en sökväg och tryck **Enter** för att förhandsgranska. Tryck **Enter** igen för att verkställa. Nästa **+** öppnar samma fält med tom sökruta redo för nästa sökväg. Med **Regex** kan exempelvis `\(Radio Edit\)` matcha parenteserna i en titel. **Förhandsgranska** listar sökvägarna vars markering ändras. **Verkställ** använder urvalet. Du kan kombinera flera sökomgångar innan du städar. Du kan flytta samtliga markerade filer, även en hel grupp. Efter **Verkställ** visas gruppnumren för de grupper som precis blev helt markerade. Vid flytt av hela grupper visas en extra Ja/Nej-fråga med gruppnumren. **Nej** avbryter hela flytten och behåller markeringarna. Under flytten visar en modal dialog aktuell sökväg och antal färdiga filer. Dialogen stängs automatiskt och den virtuella mappen uppdateras. Grupper med färre än två filer försvinner ur resultatet. När du ångrar en ny radering i huvudfönstret får filen tillbaka sina länkar i de sparade dublettresultat som finns kvar. Gruppen visas igen när den har minst två filer. Markeringarna för kvarvarande dubletter sparas när granskningsfönstret stängs. Radens högerklicksmeny innehåller också **Visa i Utforskaren**.

Välj **Lägre kvalitet** eller **Bättre kvalitet** i markeringssökningen för att jämföra filer inom varje grupp. Bättre väljer gruppens högst rankade filer, lägre väljer övriga. MP3 rankas lägst. Vid jämförelse med WAV vinner en okomprimerad AIF som har ID3-taggar eller vars filnamn slutar på `_pn.aif` (oberoende av skiftläge). WAV vinner över en otaggad AIF utan det suffixet. Grupper med likvärdiga filer eller okänd AIF-komprimering hoppas över. Välj lägg till eller ta bort markering, förhandsgranska och verkställ.

Högerklicka på en virtuell mapp och välj **Ta bort bibliotek…** för att ta bort det sparade resultatet. Musikfilerna ligger kvar.

Båda typerna av virtuella mappar sparar en ögonblicksbild. Expandera mappen för att bläddra bland träffarnas ursprungliga kataloger. Högerklicka på den virtuella mappens namn och välj **Döp om bibliotek…**. Originalfilerna ligger kvar på sina platser. Kör sökningen igen för att fånga nya träffar.

Katalogträdet visar mappar som innehåller indexerade MP3-, AIF- eller WAV-filer och deras överordnade mappar. Ett bibliotek som ligger inuti ett annat visas på båda platserna. Exempelvis kan du öppna ZipDJ både under **Dropbox → Musik 2026 → ZipDJ** och via biblioteket **ZipDJ**. Båda visar samma indexerade filer. Kommandot för att ta bort biblioteket finns på dess toppnod. Om en registrerad rot är helt tom kan du högerklicka på **Alla Bibliotek** och välja **Ta bort bibliotek…** för den sökvägen.

## Redigera en cell

Markera cellen och tryck **F2** eller håll vänster musknapp nere i cirka 0,6 sekunder. Skriv det nya värdet och spara med **Enter** eller **Tab**. **Esc** avbryter. Klickar du bort från redigeraren avslutas den pågående inmatningen utan att sparas.

| Cell | Vad som händer när du sparar |
|---|---|
| Artist, Titel, Album, Albumartist, Kommentar, År, Genre, Spårnummer, Disknummer, Kompositör, BPM | Taggen skrivs till musikfilen och ändringen blir sökbar i biblioteket. För flera artister, albumartister, genrer eller kompositörer används mellanslag, snedstreck, mellanslag, exempelvis `Alice / Bob`. År, spårnummer, disknummer och BPM tar heltal. Töm fältet för att rensa värdet. |
| Key | Tonart i Initial Key (ID3v2 TKEY). Ange exempelvis `08A`, `Am` eller `C#`. Skrivsättet bevaras. |
| Energi | Heltal 1–10 i ID3v2-fältet TXXX med beskrivningen `EnergyLevel`. Töm cellen för att ta bort värdet. |
| Filnamn | Filen får det nya namnet i samma mapp. Behåll filändelsen. |
| Sökväg | Redigeraren visar mappen. Du kan rulla i en lång sökväg utan att redigeraren stängs. Ange den fullständiga sökvägen till en befintlig destinationsmapp. Filnamnet följer med. |
| Läsfel | Visar orsaken när en fil inte kunde läsas. |

**Efter uppdateringen:** Kör **Bibliotek → Skanna nu** om bakgrundsskanning är av. Befintliga filer läses om en gång för de nya kolumnerna. Båda fälten finns i **Avancerad sökning**. Om Mixed In Key har lagt resultat enbart i kommentar eller gruppering visas de inte i de dedikerade kolumnerna. [Mixed In Keys tagginställningar](https://mixedinkey.com/workflows/add-key-and-bpm-tags/)

Efter en lyckad flytt visar raden den nya sökvägen och ligger kvar i den aktuella vyn tills vyn läses om. Byt mapp för att se det nya urvalet. Flyttar du filen utanför samtliga biblioteksmappar försvinner den från indexet. Om destinationsmappen saknas eller en fil med samma namn redan finns där visas ett felmeddelande.

## Redigera taggar

Sök på visningsnamnet eller ID3-koden, till exempel **Gruppering** eller **TIT1**. Inbäddade objekt (GEOB) är skrivskyddade. **Key · GEOB** visar filens egen beskrivning och storleken i byte. Ändra tonarten på raden **Key**. Om beskrivning saknas visas **Inbäddat objekt · GEOB**. Objekt med samma beskrivning i en fil får löpnummer från den andra förekomsten.

Markera en eller flera låtar i Musikbibliotek och välj **Redigera…** i högerklicksmenyn eller på fliken **Bibliotek** i gruppen **Taggar och filnamn**. Standardgenvägen är **Ctrl+Shift+E**. **F2** och långtryck redigerar en cell. En egen sparad genväg har företräde. Fönstret kommer ihåg storlek och maximering.

Filerna läses i bakgrunden. Varje sökväg räknas en gång. Kryssa i en tagg för att ändra den. Gemensam text markeras direkt. Kursivt `<olika värden>` är en ledtext som aldrig sparas. **Ctrl+F** söker bland taggnamnen. Dolda val är aktiva och räknas i statusraden.

| Åtgärd | Resultat |
|---|---|
| **Ersätt** | Skriver det nya värdet. Tom inmatning lämnar taggen orörd. |
| **Lägg till före** | Med `House / ` före Funk blir resultatet House / Funk. Även ` / House` fungerar som tillägg före i flervärdesfält. |
| **Lägg till efter** | Med ` / Funk` efter House blir resultatet House / Funk. |
| **Rensa tagg** | Tar bort värdet och gör textrutan tom och inaktiv. |

För tal kan du ersätta eller rensa. Ange energi 1–10 och år 1–9999. Spår och disk har separata totalantal. Numret får inte överstiga totalantalet. För Artist, Albumartist, Kompositör och Genre avgränsar exakt ` / ` flera värden. Ett namn som AC/DC är ett värde. När ett sådant snedstreck behöver bevaras i en lista uppgraderas ID3v2.3 till ID3v2.4.

**+ Lägg till tagg** skapar en egen texttagg (TXXX) i utkastet. Ange ett unikt namn och ett värde. EnergyLevel hör till Energi. En egen Artist visas som Artist · TXXX. Dubbla eller sammansatta ramar, omslag och annan skyddad data visas skrivskyddat. **Återställ** tar bort hela utkastet. **Avbryt** eller **Esc** stänger utan att skriva.

Kontrollera statusraden innan du väljer **Skriv taggar** eller **Ctrl+Enter**. Endast ändrade MP3- och AIF-filer skrivs. WAV, saknade, låsta, skrivskyddade, oläsbara eller externt ändrade filer hoppas över. En körning med ändringar skapar ett gemensamt ångersteg för lyckade filer. **Ctrl+Z** ångrar och **Ctrl+Y** gör om, även efter omstart.

## Byt namn och läs taggar på flera filer

**Spårnummer** och **Disknummer** hämtas från filens taggar. Klicka på ett nummerfält i mallen för att välja bredd. Vid namnbyte och kopiering blir spår 1 normalt `01` och på en skiva med 100 spår `001`. Saknas totalantal används högsta spårnumret på samma album och disk eller i hela den öppna spellistan. **Nr** följer listans ordning.

Vid inläsning matchar `#` en siffra, `?#` exakt två och `*#` en eller flera. Välj **Eget mönster** för exempelvis `1?#`. Då ger 101 spår 1 medan 201 inte matchar. För att läsa båda numren ur `201 - Africa.mp3`, lägg Disknummer med `#` direkt före Spårnummer med `?#`, följt av ` - ` och Titel. Resultatet blir disk 2 och spår 1.

Kryssa i **Ersätt understreck med mellanslag** för att läsa `Alan_Fitzpatrick` som Alan Fitzpatrick. Mallen matchar först hela namnet, så `_-_` fungerar som avgränsare. Om övrig text stämmer behålls befintliga &-tecken, apostrofer och parenteser. Valet sparas med mallen.

Välj **Konvertera mall** för att utgå från en enkel mall eller kryssa i **Reguljärt uttryck**. Markera en del av exempelnamnet och välj **Lägg till fält**. Upprepa för varje del som varierar. Koppla grupperna till taggar och kontrollera förhandsvisningen. Filtret ändrar bara vilka rader som visas. Hela filen hoppas över vid fel. Under **Mina mallar** kan du spara, öppna och döpa om mallar.

Markera filerna i listan och välj **Taggar och filnamn** i högerklicksmenyn eller i gruppen med samma namn på fliken **Bibliotek**. Kommandona är aktiva när minst en fil är markerad. Båda fönstren använder samma mallredigerare som **Kopiera till mapp** och visar en förhandsvisning innan något ändras. Mallen sparas till nästa gång.

- **Döp om filer från taggar…** byter namn på filerna efter mallen under **Filnamn och undermappar**. Standardmallen är Nr - Artist - Titel. **Nr** är radens plats i listans aktuella sortering. **Spellista** är namnet på den öppna spellistan. Ett `\` skapar en undermapp under filens egen mapp, och filändelsen behålls. Förhandsvisningen visar **Original**, **Nytt namn** och **Anmärkning**. Filer som redan har rätt namn markeras **Oförändrad.** och hoppas över. En fil skriver aldrig över en annan fil. Klicka på **Döp om**.
- **Läs taggar från filnamn…** delar filnamnet efter **Filnamnets mall** och skriver fälten som taggar. Standardmallen är Artist - Titel. Skriv den fria text som skiljer fälten åt, exempelvis ` - `, mellan fälten. Ett `\` matchar mappen ovanför, och **Ignorera** hoppar över en del av namnet. Bara taggfält kan läsas, och bara fälten i mallen skrivs. Förhandsvisningen har kolumnerna **Fil**, en kolumn per fält och **Status**. Bara rader med **Uppdateras** skrivs. **Taggarna stämmer** och **Hoppas över – ingen träff** lämnar filerna orörda. Du kan klicka på **Skriv taggar** även när inga taggar behöver ändras. Då visas **Inga taggar ändrades.** och inget ångersteg skapas. Skriver ett fält över ett befintligt värde visas `gammalt → nytt`. Ett filnamn som inte följer mallen eller kan delas på flera sätt hoppas över med en förklaring. Tomma fält lämnas orörda. Om ett värde är ogiltigt hoppas hela filen över. `04` blir spårnummer 4. Klicka på **Skriv taggar**.

Båda körningarna ändrar riktiga filer på disken och kan ta en stund. Under körningen visas ett förlopp. Filerna förblir markerade efteråt och statusraden visar exempelvis **Döpte om 100 filer. Ctrl+Z ångrar.** Hela körningen är ett steg i ångerhistoriken. Filer som hoppades över eller misslyckades skrivs till en logg i mappen `Loggar`, som du kan öppna i Anteckningar.

## Ångra och gör om

Ändringar av riktiga filer sparas som steg i en ångerhistorik som finns kvar efter omstart: taggändringar, namnbyten och flyttar i celler, namnbyten av mappar, **Radera**, **Kopiera till mapp**, **Döp om filer från taggar**, **Läs taggar från filnamn**, dubletter till papperskorgen och **Genre Cleanup**. **Ctrl+Z** i listan ångrar det senaste steget och **Ctrl+Y** gör om det. Huvudknappen **Ångra** i titelraden ångrar alltid det senaste steget. Pilen bredvid öppnar en meny med **Ångra** och **Gör om**. Verktygstipsen visar vilka steg som är tillgängliga. När bara **Gör om** är tillgängligt är huvudknappen dimmad och pilen aktiv. När inget steg är tillgängligt är båda dimmade. Statusraden visar vad som ångrades. Om en fil har ändrats efter steget, eller inte går att återställa, hoppas den över och listas i ett meddelande.

När du gör om en kopiering kontrollerar MyLibrary att källfilens innehåll fortfarande stämmer med kopian. Om källan ändrats hoppas filen över och du får en logg. En ändrad kopia lämnas kvar när du ångrar. Har du redan ångrat en kopiering i en äldre version som saknar kontrollsumma behöver du kopiera filen på nytt.

**Radera (till papperskorgen)** i högerklicksmenyn eller **Delete** i listan flyttar markerade filer till papperskorgen. Kommandot finns inte i egna bibliotek, där filerna är länkar. Med **Bekräfta radering** på frågar appen först.

**Inställningar → Ångra → Visa historik…** öppnar **Ångerhistorik** med alla steg. Välj ett steg och klicka på **Ångra steget** eller **Gör om steget**. Under **Filer i steget** kan du filtrera på filnamn och markera **Välj** för att bara ångra eller göra om vissa filer. **Ta bort ur historiken** tar bort steget utan att ändra filerna.

## Kortkommandon och högerklick

**Lyssna** ligger överst i båda menyerna och spelar eller pausar den högerklickade låten. Sist finns **Radera (till papperskorgen)** för filer eller **Ta bort fillänk från denna mapp** för länkar. Länkar saknar kortkommando från början.

Välj **Visa → Inställningar → Kortkommandon**. Klicka på knappen bredvid ett kommando och tryck din tangent eller kombination. Du kan använda bokstäver, siffror, F1–F12, Mellanslag, Enter och Delete med eller utan Ctrl och Shift. Vid en krock visas vilket kommando som har tangenten. **Backsteg** tar bort genvägen och **Esc** avbryter. **Återställ kortkommandon** återställer alla genvägar i låtlistan. Valen sparas direkt och gäller bara listan i Musikbibliotek. Tabellen visar standardvalen.

| Tangent | När listan har fokus | När en cell redigeras |
|---|---|---|
| Mellanslag | Spelar eller pausar den markerade låten | Skriver ett mellanslag |
| Enter | Öppnar en markerad fil med Windows standardprogram | Sparar och avslutar |
| Ctrl+C | Kopierar markerade filer så att de kan klistras in i Utforskaren | Kopierar markerad text |
| F2 | Öppnar aktuell cell för redigering | Ingen åtgärd |
| Ctrl+Shift+E | Öppnar Redigera taggar för markerade filer | Ingen åtgärd |
| Delete | Flyttar markerade filer till papperskorgen (inte i egna bibliotek) | Raderar text |
| Ctrl+Z / Ctrl+Y | Ångrar eller gör om senaste steget i ångerhistoriken | Ångrar eller gör om text |
| Tab | | Sparar och öppnar nästa synliga redigerbara cell i kolumnordningen. Fortsätter på nästa rad om det finns en. |
| Esc | | Avbryter inmatningen |

**I listan** finns även **Visa i Explorer** för att markera filen i Utforskaren och **Döp om…** för att byta filnamn. Dubbelklick i en cell öppnar filen.

**På en mapp i trädet** finns **Öppna Explorer**, **Öppna med Quick Play** och **Döp om mapp…**. Ett mappnamnbyte uppdaterar även sökvägarna till filerna under mappen. Trädets meny öppnas med högerklick, med Programtangenten eller med Shift+F10. Menyn och dess dialoger följer programmets ljusa eller mörka tema. QuickPlay tar emot den valda mappen i den kompatibla spelare som redan körs. Annars startar MyLibrary spelaren från undermappen `QuickPlay` bredvid programmet. QuickPlay sparar sin normala fönsterstorlek och sitt maximerade läge. Windows väljer position vid start.

Högerklicka på en biblioteksrot och välj **Döp om biblioteksmapp…** för att ge den ett visningsnamn. Håll pekaren över namnet för att se sökvägen. **Döp om mapp på disken…** byter namn även i Utforskaren.

### Ta bort en biblioteksmapp

Högerklicka på en tillagd mapp direkt under **Alla Bibliotek** och välj **Ta bort bibliotek…**. Kontrollera sökvägen i frågan och välj **Ja** för att ta bort den från biblioteket eller **Nej** för att avbryta. Mappen och musikfilerna ligger kvar på disken. Filer som även ingår i en annan tillagd biblioteksrot finns kvar i indexet. Du kan lägga till mappen igen via **Bibliotek → Lägg till mapp**.

## Anpassa arbetsytan

Under **Visa → Kolumner** kan du visa och dölja kolumner. Samma val finns vid högerklick på en kolumnrubrik. Dra en rubrik för att byta ordning, dra kanten för att ändra bredd och klicka på rubriken för att sortera.

Välj **Visa → Dölj automatiskt** eller använd nålen i mappanelens rubrik för att fälla in trädet till en kantflik. För pekaren över kantfliken, klicka på den eller välj **Visa → Biblioteksmappar** för att visa trädet ovanpå listan. **Visa → Nåla fast** eller panelens nål dockar panelen igen.

Välj **Visa → Frigör mappar** för att lägga mappträdet i ett eget fönster och **Visa → Docka mappar** för att docka tillbaka det. Du kan också dra panelens rubrik och släppa den på AvalonDocks dockningsmarkeringar. Dra avdelaren mellan panelerna för att ändra bredd. Stänger du mappanelen döljs den; **Visa → Biblioteksmappar** visar den igen. Dockning, automatisk döljning och flytande fönster sparas i `settings.json`. Tidigare panelinställningar används när den nya layouten saknas.

För att få tillbaka **Spelare** under låtlistan drar du det lösa fönstrets rubrik över **Musikbibliotek**. Välj den nedersta yttre pilen i markeringen mitt över listan. Släpp när förhandsvisningen ligger under listan och mappträdet fortfarande når ned till fönstrets nederkant.

Panelen **Spelare** dockas, frigörs och fälls in på samma sätt med panelens rubrik, menypil och nål. Den kan inte stängas. Dess placering sparas med övrig layout. En layout från en tidigare version utan spelarpanel ersätts av standardlayouten med spelaren under listan.

**Byt språk** via **View → Settings… → Appearance → Language**. Välj **English**, **Español** eller **Svenska**. På spanska heter vägen **Ver → Configuración… → Apariencia → Idioma** och på svenska **Visa → Inställningar… → Utseende → Språk**. Valet sparas direkt. Engelska är standard även för äldre inställningar utan språkval.

Språkvalet uppdaterar huvudfönstret, panelernas snabbmenyer, inställningarna, spelaren och sökreglerna direkt. Öppna verktygsfönster på nytt för att se det nya språket. Nästa statusmeddelande använder det valda språket. Namn på egna mappar, spellistor, taggar och söktexter ändras inte.

I förhandsgranskningen visas fel och anmärkningar om filnamnsmallar på det valda språket. Om ett namn redan finns kan du se vilket nummer som läggs till. Sökvägar visas som de är. Tekniska fel från Windows och externa bibliotek kan visas på ett annat språk.

Under **Avancerad sökning** heter operatorerna **Och**, **Eller** och **Inte**. På engelska visas **And**, **Or** och **Not** och på spanska **Y**, **O** och **No**. Skriv fortfarande `TOM` för att söka efter tomma fält. Datum för sökning skrivs alltid i formatet `2026-01-31`. Datum som visas i ångerhistoriken följer valt språk.

**Visa → Inställningar…** öppnar fönstret Inställningar. Till vänster finns kategorierna, till höger kategorins inställningar. Ändringar gäller och sparas direkt; fönstret har bara **Stäng**.

- **Utseende:** Tema **Ljust**, **Mörkt** eller **Följ Windows**, som byter tema när Windows byter. **Accentfärg** är Windows accentfärg eller en fast färg och gäller menyfliksområdet, knappar och paneler. **Återställ fönsterlayout** dockar mappanelen och spelaren som från början.
- **Kolumner:** Samma kolumnval som **Visa → Kolumner**. **Återställ kolumner** återställer bredd, ordning och synlighet.
- **Skanning:** **Bakgrundsskanning** och **Undermappar**, samma val som i menyfliken Bibliotek.
- **Filer och mappar:** Datamappen och loggmappen med **Öppna**. Felloggar i loggmappen som är äldre än angivet antal dagar (standard 30) rensas vid start. **QuickPlay** anger spelaren. Om fältet är tomt visas hela standardsökvägen under fältet. Då används `QuickPlay\QuickPlay.WinUI.exe` bredvid MyLibrary. En sökväg som inte finns sparas men visar **Filen finns inte.**
- **Ångra:** **Bekräfta radering**, **Spara historik i (dagar)** (standard 7) och **Största storlek (MB)** (standard 500) styr hur länge och hur mycket historik som sparas. **Historikens storlek** visar aktuellt utrymme, **Töm historik** rensar den och **Visa historik…** öppnar **Ångerhistorik**. **Plats** visar mappen med **Öppna** och **Ändra…**.

Temabytet gäller hela arbetsytan, det frigjorda trädet och befintliga dialoger, menyer och meddelanderutor utan omstart. Ett tidigare sparat ljust eller mörkt tema behålls vid uppdatering. Tangentbordsfokus i dialogknappar visas med en tydlig fokusram i båda teman. Trädets valda mapp behåller en markering när du arbetar i listan. Använd piltangenterna för att navigera i trädet och **menytangenten** eller **Skift+F10** för mappmenyn.

Menyflikarna **Bibliotek**, **Avancerad sökning** och **Visa** använder Fluent.Ribbon. Dubbelklicka på en flik eller använd pilen längst till höger för att minimera menyfliksområdet. Flik och minimering sparas. Tryck **Alt** för att visa tangenttips för ribbonens kommandon, även när fokus ligger i fillistan eller sökrutan. Tryck sedan flikens bokstav och kommandots bokstav, till exempel **Alt**, **V**, **I** för att öppna Inställningar. Menyfliksområdets egna texter, till exempel minimeringsmenyn, visas på svenska.

Programmet använder skalningen för den skärm där fönstret visas. Menyknapparnas texter hålls på en rad och knapparnas bredd följer texten. Vid mindre utrymme fäller ribbonen ihop sina grupper. Huvudfönstrets storlek och placering sparas i skalningsoberoende enheter; äldre pixelbaserade inställningar läses fortfarande. Vid återställning anpassas fönstret till en tillgänglig skärms arbetsyta.

MyLibrary sparar bland annat vald mapp, öppna trädgrenar, söktext och söksteg, undermappsval, tema, flik, fönsterlayout, sortering och kolumninställningar när du stänger huvudfönstret.

För en isolerad provkörning kan du starta `MyLibrary.exe --data-directory "C:\Temp\MyLibrary-prov"`. Databas, inställningar och skanningskö läses då enbart från den angivna mappen. Lägg endast till tillfälliga kopior av musikfiler om du vill prova redigering utan att påverka originalen. Vanlig start utan argument använder fortfarande `%LOCALAPPDATA%\MyLibrary`. En oläsbar inställningsfil ger ett startfel i stället för att skrivas över.

## Håll biblioteket aktuellt

När du väljer en fysisk undermapp visas först träffarna från SQLite. Med **Bibliotek → Bakgrundsskanning** aktiverat kontrolleras sedan vald mapp mot disken. **Inkludera undermappar** bestämmer om även underträdet kontrolleras. Nya eller ändrade filer läses in och försvunna träffar städas. När arbetet är klart vilar skannern tills du byter mapp eller begär en omläsning. **Alla Bibliotek**, registrerade biblioteksrötter och virtuella vyer visar indexet utan att starta en automatisk skanning.

Vid snabba mappbyten får den senaste mappen företräde. Upp till tio tidigare mappjobb kan vänta i minnet. Det äldsta faller bort när kön är full. Redan sparade kataloger behöver inte göras om när ett avbrutet jobb fortsätter.

Tryck **F5** för att läsa om aktuell vy. I en fysisk mapp, även en biblioteksrot, kontrolleras också filerna på nytt. F5 fungerar med avstängd bakgrundsskanning. **Skanna nu** startar en genomgång av alla bibliotek. En pausad skanning återupptas med **Återuppta skanning**.

Statusraden längst ned visar **Klar** i viloläge och skanningens förlopp med en förloppsindikator. Under en skanning växlar **Skanna nu** till **Pausa skanning**. Pausen gäller även efter omstart. Välj **Återuppta skanning** för att fortsätta. Den avbrutna mappen kontrolleras igen. Om du tar bort en biblioteksrot avbryts skanningen och den sparade kön rensas.

Stäng av kryssrutan om du vill styra tidpunkten själv. **Skanna nu** fungerar även då. Biblioteksindexet och inställningarna ligger under `%LOCALAPPDATA%\MyLibrary`, i `library.sqlite` respektive `settings.json`.

| Om du ser … | Prova detta |
|---|---|
| En tom lista | Välj **Alla Bibliotek**, töm snabbsökningen och rensa de avancerade stegen. Kontrollera filändelsen och kör **Skanna nu**. |
| En fil med saknade uppgifter | Visa kolumnen **Läsfel**. Ett tomt taggfält kan också betyda att filen saknar just den taggen. |
| Ett fel när du sparar | Kontrollera att filen är skrivbar och tillgänglig. Om den ändrats i ett annat program, skanna om och öppna cellen på nytt. |
| Ett fel när QuickPlay ska starta | Kontrollera sökvägen under **Visa → Inställningar… → Filer och mappar**. Med tomt fält ska `QuickPlay\QuickPlay.WinUI.exe` och spelarens övriga publicerade filer finnas bredvid MyLibrary i releasepaketet. |

I PowerShell listar `Get-MyLibraryRoot` dina anslutna bibliotek. Använd exempelvis `Find-MyLibraryTrack -Library Alla -Text natt` eller byt ut `Alla` mot ett biblioteksnamn. Fler exempel finns i [PowerShell-referensen](../src/MyLibrary_psd1.md).
