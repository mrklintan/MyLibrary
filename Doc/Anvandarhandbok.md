# Användarhandbok för MyLibrary

## Lägg till din första musikmapp

1. Starta `MyLibrary.exe` i releasemappen och välj **Bibliotek → Lägg till mapp**.
2. Välj mappen som innehåller din musik, exempelvis en musikmapp i Dropbox. MyLibrary läser ID3-taggar från filer med ändelsen **.mp3** eller **.aif** och går igenom undermapparna. WAV-filer tas också med. Titel hämtas från filnamnet utan filändelse. Filnamn och sökväg kan redigeras för WAV.
3. Välj en mapp i trädet till vänster. Till höger visas filerna och antalet träffar. **Inkludera undermappar** är förvalt. Avmarkera rutan för att visa enbart filerna direkt i mappen.

Du kan lägga till flera biblioteksmappar. Välj **Alla Bibliotek** för att söka över dem alla. Nästa gång du startar programmet öppnas det sparade biblioteket.

**Storlek** visas i B, kB eller MB (1 kB = 1 024 byte). **Längd** visar sekunder för korta klipp, minuter och sekunder för låtar, och timmar vid behov, exempelvis 6:03 eller 1:03:02. Båda listorna sorterar efter byte respektive hela sekunder. Speltiden fylls i för äldre bibliotek vid nästa skanning. Välj **Skanna nu** om bakgrundsskanning är av.

## Hitta musik

**Snabbsökningen** söker samtidigt i filnamn, artist, titel och album inom den valda vyn. Alla sökord ska förekomma, men de kan stå i olika fält och i valfri ordning. Sök exempelvis på `Bob & Alice` för att även hitta artisten `Alice feat. Bob`. Sökningen hanterar fristående `feat`, `feat.`, `featuring`, `ft`, `ft.`, `x` och `&`. Listan visar stavningen från filens taggar.

Sätt dubbla citattecken runt en fras, exempelvis `"2 Unlimited"`. I snabbsökning och **Innehåller** måste frasen stå sammanhängande inom ett och samma fält. Lägg till fria ord utanför citattecknen för att kombinera villkoren.

**Avancerad sökning** låter dig kombinera villkor. Så här hittar du låtar från 2026 med ”natt” i titeln.

1. Öppna fliken **Avancerad sökning**. Välj **År**, **Är exakt**, skriv `2026` och välj **Lägg till**.
2. Välj **OCH**, **Titel**, **Innehåller**, skriv `natt` och välj **Lägg till** igen. Uttrycket ovanför listan visar hur villkoren kombineras.
3. Använd **Ångra steg** för att ta tillbaka senaste villkoret till inmatningsfälten. **Rensa** tar bort alla avancerade steg. Töm även snabbsökrutan för att åter visa hela mappurvalet.

Du kan välja **Alla vanliga** eller ett enskilt fält, exempelvis **Kommentar**, **Genre** eller **BPM**. **Börjar med** matchar början av fältet. Varje **OCH** eller **ELLER** kombinerar nästa steg med hela uttrycket hittills. En ifylld snabbsökning läggs till sist med **OCH**.

## Spara en sökning

Välj **Avancerad sökning → Spara** för att spara de aktuella träffarna. Vald mapp, **Inkludera undermappar**, snabbsökningen och de tillagda sökstegen ingår. Resultatet öppnas under **Alla Bibliotek** som **Sök ÅÅÅÅ-MM-DD**. Flera sökningar samma dag får ett löpnummer.

## Genre Cleanup

Öppna **Bibliotek → Genre Cleanup…**. Fönstret öppnas maximerat och räknar genrer i den valda källans läsbara MP3- och AIF-filer. Välj **Källa** i fönstret eller högerklicka på en mapp eller ett bibliotek i trädet och välj **Genre Cleanup…** för att förvälja källan. Även undermappar ingår. Varje låt räknas en gång per genre. Skriv i **Filtrera källgenrer** för att visa genrer som innehåller texten, oavsett stora och små bokstäver. Töm fältet för att visa alla igen. I listan **Målgenre** visas genrerna i svensk alfabetisk ordning med låtantalet högerställt inom parentes. Du kan också skriva en egen målgenre. Om två genrer bara skiljer sig genom yttre blanksteg föreslås stavningen utan blankstegen även om den har färre låtar. Vid förhandsgranskning kontrolleras filerna för de valda genrerna. Om en fil saknas eller har bytt genre uppdateras listan och en dialog visar berörda sökvägar. Tryck Enter för att stänga dialogen med OK.

**Visa med citat** är på när fönstret öppnas. Varje genrenamn visas inom citattecken i källistan och i kolumnerna **Genre före** och **Genre efter**. Exempelvis visar `" Bassline " (1) → "Bassline" (14)` att en låt har blanksteg både före och efter genren. Du kan växla visningen med låturvalet och förhandsvisningen kvar.

1. Välj en källgenre. Listan visar förslag först, med antalet låtar i båda genrerna. Exempelvis kan **Hosue (2) → House (190)** föreslås för ett bokstavsbyte. Du kan också markera flera källgenrer med Ctrl eller Skift.
2. Bläddra i källistan med **pil upp/ned**. Tryck **Enter** eller dubbelklicka på en genre för att förhandsgranska. Fokus stannar i källistan. En ny piltryckning tömmer förhandsvisningen och inaktiverar **Verkställ**. Du kan också välja eller skriva en **Målgenre** och klicka på **Förhandsgranska**. Listan visar artist, titel, gammal och ny genre samt sökväg för varje berörd låt. Om en låt redan har målgenren behålls den en gång. Låtens övriga genrer följer med.
3. Tryck **Enter** eller klicka på **Verkställ** för att spara de förhandsgranskade ändringarna. Efter **Verkställ** återgår fokus till samma radnummer i den uppdaterade genrelistan. Om raden försvunnit längst ned markeras sista kvarvarande genre. Om du ändrar urval eller målgenre krävs en ny förhandsgranskning. Förloppsindikatorn följer skrivningen. **Avbryt** stoppar efter den pågående filen. Redan sparade ändringar kan ångras. Om en genre ändrats efter förhandsvisningen rapporteras filen som ett fel.
4. Välj **Förhandsgranska ångring**, granska låtarna och klicka på **Ångra visade ändringar**. Upprepa för att gå bakåt genom tidigare omgångar, även efter omstart. Ångringen återställer genrefältet och bevarar senare ändringar i andra taggfält. Historiken gäller ändringar gjorda med Genre Cleanup.

## Organisera musik i egna bibliotek

1. Högerklicka på **Alla Bibliotek** och välj **Nytt bibliotek…**. Samma kommando finns på menyfliken **Bibliotek**.
2. Högerklicka på ditt bibliotek och välj **Ny mapp…**. Det fungerar även i en sparad sökning och i dess undermappar. Om du exempelvis sparat sökningen **Pump up the jam** kan du skapa en mapp direkt i den, dra **Single and EP** till ett annat virtuellt bibliotek eller släppa den på **Alla Bibliotek** för att göra den fristående.
3. Klicka på en fil i högra listan. Använd **Ctrl+klick** för att välja fler enskilda filer eller **Skift+klick** för att välja ett intervall. Släpp tangenten och dra från någon av de markerade raderna till biblioteket eller en av dess mappar. En grön markering visar målmappen under dragningen. När utrymmet räcker visas även antalet filer på raden. Varje fil får en länk och kan ingå i flera mappar. Samma fil visas en gång per mapp.
4. Dra en egen mapp, ett eget bibliotek eller namnet på ett sparat sök- eller dublettresultat till en annan egen mapp eller ett annat eget bibliotek. Hela grenen följer med. För att göra den till ett fristående bibliotek igen, dra namnet tillbaka till **Alla Bibliotek**. Håll pekaren över en trädnod för att fälla ut den. Musikfilernas sökvägar på disken är desamma.
5. Klicka på en mapp för att se länkarna. **Inkludera undermappar** tar också med låtar längre ned i trädet. För att ta bort en enskild länk, öppna mappen där den lagts till och högerklicka på låten.

**Ta bort mapp…** tar bort en tom egen mapp direkt. Finns det fillänkar får du en bekräftelsefråga. Finns det undermappar varnar frågan uttryckligen för att hela grenen tas bort. På biblioteksroten heter kommandot **Ta bort bibliotek…**. Själva musikfilerna finns kvar. Tidigare sparade vanliga sökningar blir automatiskt redigerbara bibliotek nästa gång du öppnar appen. Vid en namnkrock i samma mapp får det tillkommande namnet ett löpnummer.

### Exportera ett virtuellt bibliotek

Högerklicka på ett eget bibliotek, en egen undermapp eller roten till en sparad sökning eller ett dublettresultat. Välj **Exportera**. Exporten omfattar hela det valda innehållet inklusive undermappar, oberoende av huvudlistans tillfälliga sökfilter och synliga kolumner. En sökväg som förekommer i flera undermappar exporteras en gång.

- **M3U-spellista…** sparar en UTF-8-spellista med fullständiga sökvägar till de tillgängliga musikfilerna. När exporten är klar får du frågan om du vill öppna spellistan i QuickPlay. Välj **Ja** för att öppna den eller **Nej** för att bara spara filen.
- **CSV med taggar…** sparar indexerade taggar, filnamn, sökväg, storlek i byte och längd i sekunder. Den använder Windows listavgränsare och UTF-8 med BOM. Döda länkar följer med och känns igen i kolumnen Läsfel.
- **Kopiera till mapp…** lägger musikfilerna direkt i målmappen. Vid namnkrock får nästa kopia ett nummer, exempelvis **Låt (2).mp3**. Befintliga filer skyddas även om du exporterar till samma mål igen. Om originalfilen redan ligger direkt i målmappen hoppas den över.

En M3U-fil pekar på originalen. Välj **Kopiera till mapp…** om själva musiken ska följa med till exempelvis ett USB-minne. Kopierar du samma bibliotek till samma mål igen kan det bli ytterligare numrerade kopior. En ny eller tom målmapp ger en enda uppsättning.

Statusraden visar antalet exporterade filer. Om filer hoppas över vid spellistexport eller kopiering visas också antalet och den första berörda sökvägen.

### Reparera en död fillänk

När skannern upptäcker att en länkad fil har försvunnit visas **[Död länk]** före filnamnet i dina egna virtuella bibliotek. Raden behåller de senast indexerade taggarna. Ett namnbyte via **Döp om…** eller cellen **Filnamn** uppdaterar länkarna direkt. Vid namnbyte i Utforskaren kan den gamla sökvägen behöva repareras efter skanning. Om filen åter indexeras på sin gamla sökväg fungerar länken igen.

1. Dubbelklicka på den saknade filen eller högerklicka på biblioteket och välj **Reparera döda länkar…**. Fönstret omfattar också bibliotekets undermappar.
2. Välj den döda länken och det fysiska bibliotek där du vill leta. Välj **Artist + Titel**, **Titel + Album** eller kryssa i egna fält. Alla valda fält måste innehålla värden och matcha.
3. Välj **Förhandsgranska**. En ensam träff är förmarkerad. Vid flera träffar använder du **mellanslag** för att markera de filer du vill länka.
4. Välj **Reparera markerade**. Ersättarna länkas till den mapp som ägde länken. Du kan sedan fortsätta med nästa döda länk. En fil som redan finns i mappen får bara en länk.


## Hitta dubletter

1. Välj **Bibliotek → Sök dubletter…**. Välj **Alla bibliotek**, ett bibliotek eller en mapp. Du kan också högerklicka på en fysisk eller virtuell mapp i trädet och välja **Sök dubletter…**. Guiden öppnas med mappen förvald och söker även i dess undermappar. Varje fil hör till den närmaste registrerade roten. Om både Dropbox och Dropbox\Musik 2026 är bibliotek söker valet Dropbox i sina egna mappar och hoppar över biblioteket Musik 2026. **Alla bibliotek** jämför även filer över biblioteksgränser.
2. Välj exempelvis **Artist** och **Titel**, eller välj **Filstorlek** som enda fält. Minst två olika ID3-fält eller ett filfält krävs. Alla valda fält ska ha värden och matcha. Filstorlek jämförs i byte och datum per lokal kalenderdag.
3. Välj **Nästa** för att granska fälten och sedan **Sök**. Öppna **Dublett sök ÅÅÅÅ-MM-DD**. Filer med samma nummer i kolumnen **Dublettgrupp** hör ihop. Lika storlek kan ge träff även för olika inspelningar.

När en dublettsökning eller en avancerad sökning sparas visar statusraden **Sparar sökresultat …**. Du kan fortsätta använda huvudfönstret under tiden. När resultatet är klart väljs den virtuella mappen i trädet.

Högerklicka på dublettmappen och välj **Öppna dubletter…** för att se grupperna tillsammans. Du kan också dubbelklicka på ett gruppnummer för att börja vid just den gruppen. Högerklicka på en kolumnrubrik för att välja synliga kolumner. Här finns huvudlistans fält samt Markering och Ändrad. Klicka på en rubrik för att sortera kopiorna inom varje grupp. Fönstret återställer sitt läge, sin storlek samt kolumnernas bredd och ordning.

| Tangent i fillistan | Åtgärd |
| --- | --- |
| Enter | Lyssna i Windows standardspelare. |
| Mellanslag | Växla röd markering på vald fil. |
| + eller − | Sök för att lägga till respektive ta bort markeringar. |
| Ctrl+Z | Ångra senaste markeringen eller hela senaste sökomgången. |
| Delete | Flytta de röda filerna till papperskorgen efter bekräftelse. Utan röda markeringar gäller kommandot vald fil. |

Välj ett taggfält, **Alla vanliga** eller **Sökväg** i markeringssökningen. Fältval och Regex-inställning följer med till nästa sökning. För att markera flera sökvägar i omgångar, tryck **+**, klistra in en sökväg och tryck **Enter** för att förhandsgranska. Tryck **Enter** igen för att verkställa. Nästa **+** öppnar samma fält med tom sökruta redo för nästa sökväg. Med **Regex** kan exempelvis `\(Radio Edit\)` matcha parenteserna i en titel. **Förhandsgranska** listar sökvägarna vars markering ändras. **Verkställ** använder urvalet. Du kan kombinera flera sökomgångar innan du städar. Du kan flytta samtliga markerade filer, även en hel grupp. Efter **Verkställ** visas gruppnumren för de grupper som precis blev helt markerade. Vid flytt av hela grupper visas en extra Ja/Nej-fråga med gruppnumren. **Nej** avbryter hela flytten och behåller markeringarna. Under flytten visar en modal dialog aktuell sökväg och antal färdiga filer. Dialogen stängs automatiskt och den virtuella mappen uppdateras. Grupper med färre än två filer försvinner ur resultatet. Markeringarna för kvarvarande dubletter sparas när granskningsfönstret stängs. Radens högerklicksmeny innehåller också **Visa i Utforskaren**.

Välj **Lägre kvalitet** eller **Bättre kvalitet** i markeringssökningen för att jämföra filer inom varje grupp. Bättre väljer gruppens högst rankade filer, lägre väljer övriga. MP3 rankas lägst. Vid jämförelse med WAV vinner en okomprimerad AIF som har ID3-taggar eller vars filnamn slutar på `_pn.aif` (oberoende av skiftläge). WAV vinner över en otaggad AIF utan det suffixet. Grupper med likvärdiga filer eller okänd AIF-komprimering hoppas över. Välj lägg till eller ta bort markering, förhandsgranska och verkställ.

Högerklicka på en virtuell mapp och välj **Ta bort bibliotek…** för att ta bort det sparade resultatet. Musikfilerna ligger kvar.

Båda typerna av virtuella mappar sparar en ögonblicksbild. Expandera mappen för att bläddra bland träffarnas ursprungliga kataloger. Högerklicka på den virtuella mappens namn och välj **Döp om bibliotek…**. Originalfilerna ligger kvar på sina platser. Kör sökningen igen för att fånga nya träffar.

Katalogträdet visar mappar som innehåller indexerade MP3-, AIF- eller WAV-filer och deras överordnade mappar. Ett bibliotek som ligger inuti ett annat visas på båda platserna. Exempelvis kan du öppna ZipDJ både under **Dropbox → Musik 2026 → ZipDJ** och via biblioteket **ZipDJ**. Båda visar samma indexerade filer. Kommandot för att ta bort biblioteket finns på dess toppnod. Om en registrerad rot är helt tom kan du högerklicka på **Alla Bibliotek** och välja **Ta bort bibliotek…** för den sökvägen.

## Redigera en cell

Markera cellen och tryck **F2**, högerklicka och välj **Redigera**, eller håll vänster musknapp nere i cirka 0,6 sekunder. Skriv det nya värdet och spara med **Enter** eller **Tab**. **Esc** avbryter. Klickar du bort från redigeraren avslutas den pågående inmatningen utan att sparas.

| Cell | Vad som händer när du sparar |
|---|---|
| Artist, Titel, Album, Albumartist, Kommentar, År, Genre, Spårnummer, Kompositör, BPM | Taggen skrivs till musikfilen och ändringen blir sökbar i biblioteket. För flera artister, albumartister, genrer eller kompositörer används mellanslag, snedstreck, mellanslag, exempelvis `Alice / Bob`. År, spårnummer och BPM tar heltal. Töm fältet för att rensa värdet. |
| Key | Tonart i Initial Key (ID3v2 TKEY). Ange exempelvis `08A`, `Am` eller `C#`. Skrivsättet bevaras. |
| Energi | Heltal 1–10 i ID3v2-fältet TXXX med beskrivningen `EnergyLevel`. Töm cellen för att ta bort värdet. |
| Filnamn | Filen får det nya namnet i samma mapp. Behåll filändelsen. |
| Sökväg | Redigeraren visar mappen. Ange den fullständiga sökvägen till en befintlig destinationsmapp. Filnamnet följer med. |
| Läsfel | Visar orsaken när en fil inte kunde läsas. |

**Efter uppdateringen:** Kör **Bibliotek → Skanna nu** om bakgrundsskanning är av. Befintliga filer läses om en gång för de nya kolumnerna. Båda fälten finns i **Avancerad sökning**. Om Mixed In Key har lagt resultat enbart i kommentar eller gruppering visas de inte i de dedikerade kolumnerna. [Mixed In Keys tagginställningar](https://mixedinkey.com/workflows/add-key-and-bpm-tags/)

Efter en lyckad flytt visar raden den nya sökvägen och ligger kvar i den aktuella vyn tills vyn läses om. Byt mapp för att se det nya urvalet. Flyttar du filen utanför samtliga biblioteksmappar försvinner den från indexet. Om destinationsmappen saknas eller en fil med samma namn redan finns där visas ett felmeddelande.

**Ctrl+Z i listan** ångrar den senast sparade celländringen under den aktuella körningen, även ett namnbyte eller en flytt som gjordes i cellen. En senare sparad celländring ersätter den förra ångermöjligheten.

## Kortkommandon och högerklick

| Tangent | När listan har fokus | När en cell redigeras |
|---|---|---|
| Enter | Öppnar en markerad fil med Windows standardprogram | Sparar och avslutar |
| Ctrl+C | Kopierar markerade filer så att de kan klistras in i Utforskaren | Kopierar markerad text |
| F2 | Öppnar aktuell cell för redigering | Ingen åtgärd |
| Tab | | Sparar och öppnar nästa synliga redigerbara cell i kolumnordningen. Fortsätter på nästa rad om det finns en. |
| Esc | | Avbryter inmatningen |

**I listan** finns även **Visa i Explorer** för att markera filen i Utforskaren och **Döp om…** för att byta filnamn. Dubbelklick i en cell öppnar filen.

**På en mapp i trädet** finns **Öppna Explorer**, **Öppna med Quick Play** och **Döp om mapp…**. Ett mappnamnbyte uppdaterar även sökvägarna till filerna under mappen. QuickPlay tar emot den valda mappen i den kompatibla spelare som redan körs. Annars startar MyLibrary spelaren från undermappen `QuickPlay` bredvid programmet. QuickPlay sparar sin normala fönsterstorlek och sitt maximerade läge. Windows väljer position vid start.

Högerklicka på en biblioteksrot och välj **Döp om biblioteksmapp…** för att ge den ett visningsnamn. Håll pekaren över namnet för att se sökvägen. **Döp om mapp på disken…** byter namn även i Utforskaren.

### Ta bort en biblioteksmapp

Högerklicka på en tillagd mapp direkt under **Alla Bibliotek** och välj **Ta bort bibliotek…**. Kontrollera sökvägen i frågan och välj **Ja** för att ta bort den från biblioteket eller **Nej** för att avbryta. Mappen och musikfilerna ligger kvar på disken. Filer som även ingår i en annan tillagd biblioteksrot finns kvar i indexet. Du kan lägga till mappen igen via **Bibliotek → Lägg till mapp**.

## Anpassa arbetsytan

Under **Visa → Kolumner** kan du visa och dölja kolumner. Samma val finns vid högerklick på en kolumnrubrik. Dra en rubrik för att byta ordning, dra kanten för att ändra bredd och klicka på rubriken för att sortera.

Klicka på **Lossa nålen** för att fälla in trädet. För pekaren över pilen vid vänsterkanten för att visa mapparna ovanpå listan. Panelen fälls in när pekaren lämnar den. **Nåla fast** låser panelen till vänster igen. Läget sparas när du stänger programmet.

Välj **Visa → Docka / frigör mappar** för att lägga mappträdet i ett eget fönster eller docka tillbaka det. Dra avdelaren mellan panelerna för att ändra bredd. **Visa → Växla tema** växlar mellan ljust och mörkt även i appens dialoger, snabbmenyer och undermenyer. I mörkt tema behåller vald mapp en blå markering när du arbetar i listan.

MyLibrary sparar bland annat vald mapp, öppna trädgrenar, söktext och söksteg, undermappsval, tema, flik, fönsterlayout, sortering och kolumninställningar när du stänger huvudfönstret.

## Håll biblioteket aktuellt

När du väljer en fysisk undermapp visas först träffarna från SQLite. Med **Bibliotek → Bakgrundsskanning** aktiverat kontrolleras sedan vald mapp mot disken. **Inkludera undermappar** bestämmer om även underträdet kontrolleras. Nya eller ändrade filer läses in och försvunna träffar städas. När arbetet är klart vilar skannern tills du byter mapp eller begär en omläsning. **Alla Bibliotek**, registrerade biblioteksrötter och virtuella vyer visar indexet utan att starta en automatisk skanning.

Vid snabba mappbyten får den senaste mappen företräde. Upp till tio tidigare mappjobb kan vänta i minnet. Det äldsta faller bort när kön är full. Redan sparade kataloger behöver inte göras om när ett avbrutet jobb fortsätter.

Tryck **F5** för att läsa om aktuell vy. I en fysisk mapp, även en biblioteksrot, kontrolleras också filerna på nytt. F5 fungerar med avstängd bakgrundsskanning. **Skanna nu** startar en genomgång av alla bibliotek. En pausad skanning återupptas med **Återuppta skanning**.

Under en skanning växlar **Skanna nu** till **Pausa skanning**. Pausen gäller även efter omstart. Välj **Återuppta skanning** för att fortsätta. Den avbrutna mappen kontrolleras igen. Om du tar bort en biblioteksrot avbryts skanningen och den sparade kön rensas.

Stäng av kryssrutan om du vill styra tidpunkten själv. **Skanna nu** fungerar även då. Biblioteksindexet och inställningarna ligger under `%LOCALAPPDATA%\MyLibrary`, i `library.sqlite` respektive `settings.json`.

| Om du ser … | Prova detta |
|---|---|
| En tom lista | Välj **Alla Bibliotek**, töm snabbsökningen och rensa de avancerade stegen. Kontrollera filändelsen och kör **Skanna nu**. |
| En fil med saknade uppgifter | Visa kolumnen **Läsfel**. Ett tomt taggfält kan också betyda att filen saknar just den taggen. |
| Ett fel när du sparar | Kontrollera att filen är skrivbar och tillgänglig. Om den ändrats i ett annat program, skanna om och öppna cellen på nytt. |
| Ett fel när QuickPlay ska starta | Kontrollera att `QuickPlay\QuickPlay.WinUI.exe` och spelarens övriga publicerade filer finns bredvid MyLibrary i releasepaketet. |

I PowerShell listar `Get-MyLibraryRoot` dina anslutna bibliotek. Använd exempelvis `Find-MyLibraryTrack -Library Alla -Text natt` eller byt ut `Alla` mot ett biblioteksnamn. Fler exempel finns i [PowerShell-referensen](../MyLibrary_psd1.md).
