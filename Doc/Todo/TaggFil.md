# Taggar, filnamn och export

[Implementeringsplan och passlista](TaggFil-pass.md)

## Godkänt förslag i original

Nedan återges det tidigare svaret ordagrant. [Genomförandeplanen](TaggFil-pass.md) har företräde för spellistor och nummerhantering. Kravet i avsnitt 9 på exakt lagring av inledande nollor utgår. Spår och Disk sorteras numeriskt. Nollutfyllnad gäller filnamnen.

---

Jag tycker att vi ska vidareutveckla den befintliga mallhanteringen till en gemensam lösning för **Tagg → Fil, Fil → Tagg och Export**, med ett enkelt läge och ett avancerat regexläge.

Jag har undersökt befintlig kod. Spårnummer finns redan som taggfält och i mallhanteringen. Disknummer saknas däremot. Vi har också en fungerande förhandsgranskning som vi kan återanvända.

## 1. Tre separata nummerfält

| Fält | Källa | Betydelse |
|---|---|---|
| Nr | MyLibrary | Ordning i listan eller spellistan |
| Spår | ID3 `TRCK` | Spårnummer på skivan |
| Disk | ID3 `TPOS` | Skivnummer i albumet |

Alla tre ska kunna användas vid namnbyte och export. Vid Fil → Tagg är endast Spår och Disk skrivbara av dessa tre.

## 2. Tagg → Fil

Spårnummer kan förekomma i flera format.

| ID3-värde | Filnamnsvärde |
|---|---|
| `1` | `01` |
| `01` | `01` |
| `1/12` | `01` |
| `01/12` | `01` |
| `9/120` | `009` |
| `99/120` | `099` |
| `100/120` | `100` |

Jag föreslår följande regler.

- Minst två siffror för spårnummer.
- Från och med 100 spår används tre siffror.
- Albumets angivna antal spår styr i första hand.
- Saknas totalantal används högsta kända spårnummer inom respektive album och disk.
- Disknummer har som standard en siffra, men kan formateras med två.
- Befintliga totalantal i ID3 bevaras vid redigering.

### Exempel på mallar

| Mall | Resultat |
|---|---|
| `[Spår] - [Titel]` | `01 - Africa.mp3` |
| `[Disk][Spår] - [Titel]` | `101 - Africa.mp3` |
| `[Disk]-[Spår] - [Titel]` | `1-01 - Africa.mp3` |
| `CD[Disk]\[Spår] - [Titel]` | `CD1\01 - Africa.mp3` |
| `[Nr] - [Artist] - [Titel]` | `07 - Toto - Africa.mp3` |
| `[Nr] - [Disk][Spår] - [Titel]` | `07 - 101 - Toto - Africa.mp3` |

Jag skulle även låta användaren klicka på ett nummerfält i mallredigeraren och välja formatering.

- Automatisk
- 1 siffra
- 2 siffror
- 3 siffror

Antalet anger minsta bredd. Vi kapar aldrig ett nummer.

## 3. Fil → Tagg – enkelt läge

Din idé med `*`, `?` och `#` är bra. Jag föreslår att vi definierar dem så här.

| Tecken | Betydelse |
|---|---|
| `#` | En obligatorisk siffra |
| `?` | Ytterligare exakt en siffra |
| `*` | Noll eller flera ytterligare siffror |
| Övrig text | Måste matcha bokstavligt |

Mönstret kopplas till det valda fältet, exempelvis Spår eller Disk.

### Matchning

| Filnamn | `*#` | `?#` | `1?#` | `2?#` | `??#` |
|---|---:|---:|---:|---:|---:|
| `1 - Låt.mp3` | 1 | — | — | — | — |
| `01 - Låt.mp3` | 01 | 01 | — | — | — |
| `12 - Låt.mp3` | 12 | 12 | — | — | — |
| `101 - Låt.mp3` | 101 | — | 01 | — | 101 |
| `201 - Låt.mp3` | 201 | — | — | 01 | 201 |
| `215 - Låt.mp3` | 215 | — | — | 15 | 215 |

Den fasta ettan i `1?#` är alltså ett matchningsvillkor. Den ingår aldrig i det extraherade spårnumret.

### Kombinera Disk och Spår

Här blir det riktigt användbart.

**Filnamn**

`201 - Toto - Africa.mp3`

**Mall**

`[Disk #][Spår ?#] - [Artist] - [Titel]`

**Resultat**

| ID3-fält | Värde |
|---|---|
| Disk | 2 |
| Spår | 01 |
| Artist | Toto |
| Titel | Africa |

Samma princip kan användas för mappar.

**Sökväg**

`Toto\Toto IV\CD2\01 - Africa.mp3`

**Mall**

`[Artist]\[Album]\CD[Disk #]\[Spår ?#] - [Titel]`

Det passar bra ihop med den befintliga mallhanteringen, som redan kan läsa information från överordnade mappar.

## 4. Gör det enkelt för användaren

Jag skulle undvika att användaren behöver lära sig mönsterspråket för vanliga situationer.

När man lägger till Spår eller Disk öppnas en liten meny.

```text
Spårnummer
──────────────────────────────────
● Valfritt antal siffror    *#
○ Exakt 1 siffra             #
○ Exakt 2 siffror           ?#
○ Exakt 3 siffror          ??#
○ Eget mönster           [1?#]

Exempel
101 - Africa.mp3  →  01
102 - Rosanna.mp3 →  02
201 - Hold On.mp3 →  Ingen träff
```

Användaren får direkt återkoppling mot sina egna markerade filer.

## 5. Fil → Tagg – avancerat regexläge

Jag tycker absolut att vi ska ha regex för hela filnamnet och samtliga skrivbara taggfält.

Det är praktiskt möjligt i .NET.

Fönstret får två lägen.

**Enkel mall | Reguljärt uttryck (Regex)**

### Exempel

Filnamn `201 - Toto - Africa.mp3`

```regex
^(\d)(\d{2}) - (.+?) - (.+)$
```

Under uttrycket visas automatiskt identifierade grupper.

| Grupp | Exempelvärde | Spara i |
|---|---|---|
| 1 | `2` | Disk ▾ |
| 2 | `01` | Spår ▾ |
| 3 | `Toto` | Artist ▾ |
| 4 | `Africa` | Titel ▾ |

Varje grupp har en rullista med tillgängliga ID3-fält samt **Ignorera**.

Jag skulle även stödja namngivna grupper.

```regex
^(?<disc>\d)(?<track>\d{2}) - (?<artist>.+?) - (?<title>.+)$
```

Kända gruppnamn kan då kopplas automatiskt till rätt taggfält.

## 6. Visuell regexbyggare

Det här tycker jag är den viktigaste delen för användarvänligheten.

Användaren väljer ett exempelfilnamn.

```text
201 - Toto - Africa
```

Markerar sedan delar av namnet med musen och väljer vad de representerar.

| Markerad text | Användarens val | Genererad regex |
|---|---|---|
| `2` | Disk, exakt en siffra | `(\d)` |
| `01` | Spår, exakt två siffror | `(\d{2})` |
| ` - ` | Fast text | ` - ` |
| `Toto` | Artist | `(.+?)` |
| ` - ` | Fast text | ` - ` |
| `Africa` | Titel | `(.+)` |

Programmet bygger uttrycket automatiskt.

### Byggarens verktyg

- Fast text
- Valfri text
- En eller flera siffror
- Exakt antal siffror
- Mellanslag
- Valfritt avsnitt
- Ignorera
- Start och slut
- Infoga taggfält

Fasta tecken som parenteser, punkter och hakparenteser escap­as automatiskt.

Jag skulle också lägga till **Konvertera enkel mall till regex**. Då kan användaren börja enkelt och fortsätta i avancerat läge när det behövs.

## 7. Gemensam förhandsgranskning

Båda lägena använder samma förhandsgranskning.

| Filnamn | Disk | Spår | Artist | Titel | Status |
|---|---:|---:|---|---|---|
| 101 - Toto - Africa.mp3 | 1 | 01 | Toto | Africa | 🟢 |
| 102 - Toto - Rosanna.mp3 | 1 | 02 | Toto | Rosanna | 🟢 |
| 201 - Toto - Hold On.mp3 | 2 | 01 | Toto | Hold On | 🟢 |
| Toto - Pamela.mp3 | | | | | 🔴 Ingen träff |

Jag föreslår dessutom filter för:

- Alla filer
- Ändrade
- Oförändrade
- Ingen träff
- Fel och tvetydiga träffar

Filer med tvetydig matchning eller fel hoppas över. Regex får en tidsgräns så att ett felaktigt uttryck inte låser applikationen. Befintlig ångra- och gör om-funktion återanvänds.

## 8. Spara egna mallar

Det kommer sannolikt att finnas återkommande filnamnsformat från olika musikleverantörer.

Exempel på sparade mallar:

- ZipDJ
- Beatport
- Album – enkel CD
- Album – dubbel CD
- Artist - Titel
- DiskSpår - Artist - Titel

Både enkla mallar och regexmallar med gruppkopplingar ska kunna sparas, döpas om och återanvändas.

## 9. Viktig teknisk detalj

Jag har hittat en sak i nuvarande implementation som vi behöver ta hänsyn till.

MyLibrary normaliserar för närvarande spårnummer till heltal. Det innebär att `01` blir `1` innan det skrivs via TagLib.

Om vi vill att själva ID3-taggen ska innehålla exakt `01`, som i ditt exempel, behöver vi ändra detta medvetet. Vi behöver också bevara befintliga värden som `01/12` och `2/3` vid ändringar.

Jag rekommenderar att vi skiljer på:

- **ID3-värde** – exempelvis `01/12`.
- **Numeriskt värde** – `1` för sortering och sökning.
- **Filnamnsvärde** – `01` enligt vald formatering.

Disknummer bör dessutom bli ett fullvärdigt biblioteksfält med stöd för skanning, redigering, sökning och PowerShell.

## 10. Föreslagen implementationsordning

| Pass | Innehåll |
|---|---|
| P01 | Inventering och specifikation av nummerhantering |
| P02 | ID3 Spår, Disk och totalantal |
| P03 | Databas, skanning, kolumner och sökning |
| P04 | Nummerformatering i Tagg → Fil och Export |
| P05 | Mönstermotor för `*`, `?` och `#` |
| P06 | Enkel mallredigerare med nummermönster |
| P07 | Regexmotor och gruppkoppling |
| P08 | Visuell regexbyggare |
| P09 | Sparade mallar |
| P10 | Förhandsgranskning och felhantering |
| P11 | Tester, ångra och regressionskontroll |
| P12 | Språkstöd, UX-granskning och handböcker |

Varje pass bör kunna avslutas och återupptas separat, precis som vi gjorde med språkstödet.

**Min rekommendation är att genomföra hela konceptet.** Den befintliga mallmotorn ger oss en bra grund. Framför allt tycker jag att möjligheten att markera delar av ett verkligt filnamn och tilldela dem ID3-fält kan göra regex användbart även för personer som aldrig har skrivit ett reguljärt uttryck.

Jag har ännu inte ändrat någon kod eller skapat några plandokument.
