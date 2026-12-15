# Uppgift: Ny funktion "Skapa DJ set" i mitt Music Library-program

Programmet är en Music Library där varje låt har BPM, Genre, Key (Camelot), Energy m.m. Jag vill lägga till en ny funktion som hjälper mig bygga DJ-set (EDM) genom att föreslå låtar som passar ihop med den senaste låten i setet.

## Innan du börjar
1. Läs igenom den befintliga koden i det här projektet. Ta reda på:
   - hur låtdata lagras och hur bibliotek (library) är modellerade,
   - hur låtlistan och dess kolumner byggs,
   - hur Camelot-nycklar och deras färger visas,
   - hur programmet spelar upp ljud idag, och om BASS-biblioteket redan finns i projektet,
   - om programmet redan har waveform-data för låtarna.
2. Återanvänd befintliga komponenter, kolumnlogik, färgläggning och stilar där det går. Bygg inget parallellt.
3. **Referensprojekt:** mitt projekt **Quickplay** är ett *annat* projekt, men du känner till det. Använd det som exempel och inspiration för spelaren (BASS-initiering, val av ljudenhet, uppspelning från en viss position, waveform och klick-för-att-hoppa). Kopiera och anpassa det som behövs till det här projektet. Ändra inte Quickplay, och skapa inget beroende mellan projekten.
4. Skriv en kort plan (vilka filer som ändras och vilka som skapas, och vad du hämtar från Quickplay) och ställ eventuella frågor innan du kodar. Bryt inte befintlig funktionalitet.
5. Arbetsordning: bygg **spelaren (avsnitt 0) först**, och därefter fönstret "Skapa DJ set".

## Start av funktionen
- Högerklick på en låt i biblioteket ger menyvalet **"Skapa DJ set"**.
- Valet öppnar ett **nytt fönster**. Den valda låten är första låten i spellistan.
- Fönstret har fyra delar uppifrån och ner: **filter**, **sökresultat**, **spellista** och **spelare** (dockad längst ner).

## 0. Spelare (bygg först)
Det här projektet har ännu ingen spelare för det här. Skapa den innan fönstret.

- **Ljudmotor:** BASS-biblioteket. Kontrollera först om BASS redan finns i det här projektet. Om det saknas, lägg till det på samma sätt som i Quickplay (samma wrapper och samma sätt att initiera), anpassat till det här projektets språk och plattform. Initiera BASS en enda gång för hela programmet, inklusive val av ljudenhet, och dela initieringen med spelaren så att ingen annan del behöver göra en egen.
- **Placering:** egen, fristående spelarkomponent (eget fönster/panel), dockad och fast nålad längst ner i fönstret.
- **Design:** minimal. En play/paus-ikon (växlar mellan de två lägena) och en **klickbar waveform**. Ett klick i waveformen hoppar till den positionen. Visa ett tydligt spelhuvud.
- **Oberoende:** spelaren ska inte ha några beroenden till fönstret "Skapa DJ set" (ingen koppling till spellista eller sökresultat), eftersom den ska återanvändas i andra fönster. Ge den ett enkelt gränssnitt: ladda låt, starta på en viss position (procent), spela/paus, stoppa, samt position, längd och händelser (spelar, pausad, slut, position).
- **Waveform:** använd befintlig waveform-data om den finns. Annars skapas den med BASS i bakgrunden, utan att gränssnittet fryser, och cachas. Titta på hur Quickplay gör.
- Uppspelningen stoppas när fönstret som spelaren ligger i stängs.

## 1. Filter (överst)
Sökningen utgår alltid från **den sista låten i spellistan**, kallad "baslåten" nedan. Dess BPM, key och energy styr sökningen.

### Bibliotek
- Dropdown (enkelval) med **de bibliotek som finns** och alternativet **"Alla"**.
- Förvalt är det bibliotek som den valda låten (den första i spellistan) tillhör.
- Sökresultatet hämtas bara från valt bibliotek, eller från alla bibliotek om "Alla" är valt.

### BPM
- Reglage för tillåten BPM-skillnad i procent från baslåten: ±2 %, ±4 %, ±6 %, ±8 %. Förvalt är ±4 %.
- Visa det BPM-intervall som reglaget ger i verkliga tal, till exempel "122–134 BPM".
- Kryssruta **"Halv/dubbel tid"**: tar även med låtar med halva eller dubbla BPM (70 ↔ 140). Av som standard.

### Mix-stil (Camelot), dropdown med flerval
Alternativen är grupperade. Användaren kan antingen välja en hel grupp eller bocka i enskilda stilar.

**Camelot-färger:** Camelot-nycklar har kända färger (officiell Camelot Wheel: https://mixedinkey.com/camelot-wheel/). Programmet visar redan Camelot-nycklar med färg, så återanvänd den funktionen. Använd samma färgade key-badge överallt i fönstret där en Camelot-key visas: kolumner i sökresultat och spellista samt tooltips och förklaringar för mix-stilarna. Finns ingen sådan färgläggning i programmet, använd färgerna från Camelot Wheel-bilden på sidan ovan.

Camelot-nyckeln består av en siffra (1–12) och en bokstav (A = moll, B = dur). Siffrorna går i en cirkel: 12 ligger bredvid 1. Siffrorna är positioner på hjulet och inte halvtoner.

**Beräkning:** `ny_siffra = ((siffra − 1 + steg) mod 12) + 1`. Alla steg nedan räknas med den formeln, så att 12 → 1 och 1 → 12 blir rätt.

Grupp **Basic** (förvalt, bra grund för det mesta). Gruppen väljer alla fem:

| Stil | Regel | Exempel från 8A |
|---|---|---|
| **Perfekt match** (Same key) | samma siffra, samma bokstav | 8A |
| **Relativ dur/moll** | samma siffra, byt bokstav | 8B |
| **Ett steg ned** | −1, samma bokstav | 7A |
| **Ett steg upp** | +1, samma bokstav | 9A |
| **Energy Boost** | +2, samma bokstav | 10A |

Energy Boost ger ett märkbart lyft. Det passar när arrangemang och energi stödjer det, så använd den med avsikt trots att den ligger i Basic.

Grupp **Avancerat** (djärvare drag som används med avsikt):

| Stil | Regel | Exempel från 8A | Kommentar |
|---|---|---|---|
| **Jaws Mix** | −5 (= +7), samma bokstav | 3A | Tydlig kontrast. Passar vid fraskifte, breakdown eller drop. |
| **Pay Attention Mix** | −3 (= +9), samma bokstav | 5A | Kan sticka ut. Kräver kort överlappning om melodierna krockar. |
| **Energy Dip** (extra) | −2, samma bokstav | 6A | Märkbar sänkning. |
| **Diagonal** (extra) | ±1 och byt bokstav | 9B / 7B | Färgskifte, ofta fint på breakdowns. |

Samma regler gäller för B-nycklar. Från 8B blir till exempel Perfekt match 8B, Relativ 8A, Ett steg ned 7B, Ett steg upp 9B och Energy Boost 10B. Alla stilar har olika regler, så en låt matchar högst en stil mot baslåten.

**Power Block** är inte ett nyckelförhållande. Det är ett sätt att köra flera låtar i samma key i rad. Gör det inte till ett filter. Visa i stället en liten hjälptext vid Perfekt match, till exempel "Tips: flera låtar i samma key i rad ger ett Power Block". Visa gärna hur många låtar i samma key som finns i sökresultatet.

Regler för valet:
- Valet av hel grupp och valet av enskilda stilar ska hänga ihop. Bockar användaren ur en stil i Basic ska gruppen visas som delvis vald. Samma gäller Avancerat.
- Varje stil har en kort förklarande tooltip (regel + exempel från baslåtens key, till exempel "Energy Boost: +2 → 10A").
- Tooltipen ska utgå från baslåtens verkliga key, så att användaren ser vilka nycklar varje stil ger just nu.

### Genre, sökbar dropdown
- Sökbar lista över alla genrer som finns i valt bibliotek (eller i alla bibliotek vid "Alla").
- Användaren **lägger till de genrer hen vill söka på**. De visas som borttagbara chips.
- **Genren från den första låten är förvald.** Om den saknar genre ska genrefiltret vara tomt (alla genrer).
- Ett sökresultat matchar om låtens genre är **någon av** de valda genrerna.

### Energy, dropdown med flerval
- Energy är ett heltal 1–10 och motsvarar låtens peak energy.
- Förvalt: baslåtens energy −1, ±0 och +1.
- Visa gärna snabbval: "Upp", "Samma", "Ner".

## 2. Sökresultat (mitten)
Resultatlistan visar låtar som uppfyller **alla** filter samtidigt (Bibliotek, BPM, Mix-stil, Energy, Genre), utifrån baslåten.

- **Kolumner:** samma kolumner och samma kolumnfunktioner som i huvudprogrammet (sortering, kolumnbredd, kolumnval och liknande). Återanvänd huvudprogrammets listkomponent. Extra kolumner som är anpassade för DJ-listan är okej, till exempel Mix-stil, BPM-skillnad och Energy-skillnad. De ska ingå i samma kolumnsystem (sorterbara, justerbara och möjliga att dölja).
- **Utesluta:** låtar som redan finns i spellistan ska inte föreslås. Låtar som saknar key eller BPM ska inte med i sökresultatet. Visa en liten notis om hur många som uteslutits av det skälet.
- **Standardsortering:** bäst matchning först. Rangordna i första hand efter mix-stil i denna ordning: Perfekt match, Relativ dur/moll, Ett steg ned/upp, Energy Boost, Energy Dip, Diagonal, Pay Attention Mix, Jaws Mix. Därefter minst BPM-skillnad i procent, och sist hur väl energin passar. Användaren kan ändra sorteringen via kolumnerna.

### Visuell information per rad (jämfört med baslåten)
Raderna ska ge samma tydliga överblick som DJ.Studios Harmonize-vy. Referensbild: https://dj.studio/_next/image?url=%2Fi%2FAZP3iduqVRfOSQTcco1Yhz%2Fcmw4u4c9gur5w07w14ibk2o7v&w=768&q=75 (källa: https://dj.studio/harmonize). Där har varje rad en färgad key-badge, ett energinummer, en mood-ikon och BPM. Gör motsvarande här:
- **Camelot mix-stil:** en tydlig badge med stilens namn ("Perfekt match", "Relativ dur/moll", "Ett steg upp", "Energy Boost", "Jaws Mix" osv.), med egen färg eller ikon per stil. De fyra första Basic-stilarna får lugna färger. Energy Boost får en tydlig accentfärg eller ikon så att man ser att det är ett lyft. De avancerade stilarna får signalfärger. Key-badgen visas med Camelot-färg enligt avsnittet Camelot-färger ovan.
- **BPM:** pil upp eller ner och skillnaden i procent, till exempel "▲ +1,6 %". Färgkoda efter tabellen: ≤2 % grön (perfekt), ≤4 % ljusgrön/gul (okej), ≤6 % orange (gränsfall), ≤8 % röd (sista utväg).
- **Energy:** pil upp eller ner och skillnaden, till exempel "▲ +1" eller "▼ −2".

### Förhandslyssning
- Markera en rad (klick eller piltangenter upp/ner). **Mellanslag** laddar den markerade låten i spelaren (avsnitt 0) och startar **30 % in i låten**. Mellanslag igen pausar.
- Om en annan rad markeras och mellanslag trycks medan en låt spelar, byts uppspelningen till den nya låten.
- Spelarens waveform visar den laddade låten, och ett klick i waveformen hoppar till den positionen.
- Förhandslyssningen stoppas när fönstret stängs.

### Lägg till i spellistan
- En knapp **"Lägg till"** (och gärna även dubbelklick eller Enter) lägger den markerade låten **sist** i spellistan.
- Direkt efter att en låt lagts till **uppdateras sökningen automatiskt**, med den nya sista låten som ny baslåt. Filtren behåller användarens val, men energy-förvalet följer den nya baslåten bara om användaren inte själv ändrat energy-filtret.

## 3. Spellista (nederst, ovanför spelaren)
- Kolumner: **Artist, Titel, BPM, Key**. Lägg gärna till **Energy**, eftersom det hjälper att se energikurvan. Key visas med Camelot-färg.
- Första låten är den som högerklickades i biblioteket.
- Varje rad har ett drag-handtag till vänster för att ändra ordning och en papperskorg till höger för att ta bort låten (som i DJ.Studios spellista). Om den sista låten ändras ska sökningen uppdateras utifrån den nya sista låten.
- Mellan låtarna kan man visa samma mix-stil/BPM/energy-indikator som i sökresultatet (övergången från föregående låt), så att man ser hela kedjan.
- Visa antal låtar och total speltid.

## Kunskapsbas: så skapas ett bra DJ-set (använd som logik i sökningen)

Tre regler för nästa låt:
1. **Key**: låtarna ska låta bra tillsammans när de mixas (Camelot Wheel, se ovan).
2. **BPM**: temposkillnaden ska gå att överbrygga utan att det låter fel.
3. **Energi**: setet ska ha en våg, inte en rak linje.

**BPM-skillnad i procent:** ±2 % perfekt, ±4 % okej (funkar för de flesta mixar), ±6 % gränsfall (undvik om möjligt), ±8 % sista utväg, över 8 % bara för specialfall. Större skillnader kan lösas med halv/dubbel tid (70 BPM ↔ 140 BPM).

**Key:** Basic-dragen (samma key, relativ dur/moll, ±1) är grunden och har låg risk. Energy Boost (+2) ingår i Basic men ger ett mer märkbart skifte, så använd den för att lyfta energin. De avancerade dragen ger ett mer avsiktligt skifte. En kompatibel key är en bra startpunkt men ingen garanti. Fraser, tempo, sång och basgångar avgör om blandningen låter bra, och användaren provlyssnar själv.

**Energi:** skala 1–10 (1–3 ambient/intro, 4–5 lugn groove, 6–7 drivande, 8–9 peak, 10 används sparsamt). Ett bra set har toppar och dalar. Dalarna gör topparna starkare, och throwbacks passar bra i dalar. Ett byte av key höjer inte energin av sig självt. Det är låtvalet, timingen och överlappningens längd som avgör. Exempel på kurvor:
- Warm-up: 5, 5, 6, 6, 7, 6, 6, 7, 8, 7, 7, 6 (varje topp lite högre än den förra)
- Peak-time: 8, 8, 6, 7, 6, 7, 9, 7, 8, 8, 6, 7, 9, 8, 6 (följ en stor topp med en lugnare låt)
- Closing: 7, 8, 7, 6, 6, 5, 5, 4 (trappa ner mjukt)

Sökningen föreslår bara nästa låt. Användaren avgör själv hur kurvan ska se ut. Gör gärna förvalet av energy "våg-vänligt" (inte bara högsta energin).

## Acceptanskriterier
1. **Spelaren** är byggd på BASS, som initieras en enda gång för programmet, på samma sätt som i Quickplay. Den är dockad och fast nålad längst ner, har play/paus-ikon och en klickbar waveform, och är en oberoende komponent som kan sättas in i andra fönster.
2. Högerklick på en låt ger "Skapa DJ set" som öppnar ett nytt fönster med låten i spellistan, och med dess genre och bibliotek förvalda.
3. Bibliotek-dropdownen visar biblioteken och "Alla". Den valda låtens bibliotek är förvalt, och sökresultatet följer valet.
4. BPM-, Mix-stil-, Energy- och Genre-filtren fungerar och kombineras korrekt.
5. Camelot-cirkeln hanteras rätt med formeln ovan. Testfall: 11A + Energy Boost = 1A, 12A + Ett steg upp = 1A, 1A + Ett steg ned = 12A, 2A + Jaws Mix = 9A, 2A + Pay Attention Mix = 11A, 8A + Relativ = 8B.
6. Gruppen Basic väljer de fem basstilarna (Perfekt match, Relativ dur/moll, Ett steg ned, Ett steg upp, Energy Boost). Gruppen Avancerat väljer de avancerade, och enskilda stilar kan väljas fritt. Delvis vald grupp visas rätt.
7. Överallt i fönstret där en Camelot-key visas har den samma färg som i huvudprogrammet.
8. Sökresultatet utgår alltid från sista låten i spellistan och visar bibliotekets kolumner med fungerande kolumnfunktioner. Eventuella extra DJ-kolumner ingår i samma kolumnsystem.
9. Varje resultatrad visar mix-stilens namn, BPM upp/ner (med procent och färg) och energy upp/ner.
10. Mellanslag förhandslyssnar via spelaren 30 % in i låten och pausar. Byte av markerad rad byter låt, och ett klick i waveformen hoppar i låten.
11. "Lägg till" lägger låten sist i spellistan och uppdaterar sökresultatet direkt.
12. Spellistan visar Artist, Titel, BPM och Key (plus Energy) och går att ordna om och ta bort från.
13. Tomt sökresultat ger ett tydligt meddelande med förslag, till exempel "Prova högre BPM-tolerans eller fler mix-stilar".
14. Befintlig funktionalitet i det här programmet fungerar som förut. Quickplay är oförändrat och har inga beroenden till det här projektet.

Börja med att läsa koden och leverera planen. Fråga om något är oklart innan du implementerar, och bygg spelaren (avsnitt 0) först.