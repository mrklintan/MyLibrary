# MyLibrary.psd1 – referens för AI-agenter

Använd modulen för att hitta indexerade MP3-, AIF- och WAV-filer, läsa deras taggar, redigera ID3-taggar eller visa den SQL-fråga som MyLibrary skulle köra. Appen sköter skanningen. Sökkommandona läser det befintliga SQLite-indexet och fungerar även när appens fönster är stängt.

## Import

Modulversion 1.5.0 kräver Windows PowerShell 5.1 eller PowerShell 7 på Windows. Sökning och SQL-generering startar `MyLibrary.exe --search-api` i releasemappen ovanför modulen och kräver inget `dotnet` i PATH. Använd modulen tillsammans med den MyLibrary.exe som byggts från samma kodversion. Ladda om med `Import-Module -Force` om en äldre version redan är importerad.

```powershell
Import-Module 'C:\Git\MyLibrary\Release\PowerShell\MyLibrary.psd1' -ErrorAction Stop
```

## Språk och visning

Modulen läser `UiLanguage` från `%LOCALAPPDATA%\MyLibrary\settings.json` vid varje kommando, även när appen är stängd. Med `-Database` används först `settings.json` bredvid databasen. Om den filen saknas används appens vanliga inställningar. En oläsbar fil eller en saknad eller okänd språkkod ger engelska. Språkbytet gäller nästa anrop i samma session. Redan hämtade objekt behåller sitt visningsspråk.

Språket påverkar standardvyer, modulens egna fel och åtgärdstexten i `-WhatIf` och bekräftelser. PowerShell styr sina egna systemtexter och valideringsfel. Okända tekniska fel visas med en inledning på valt språk följd av originalfelet.

| Kod | Fält i vyn | Jämförelse | Operator |
|---|---|---|---|
| en | Title | Contains | And |
| es | Título | Contiene | Y |
| sv | Titel | Innehåller | Och |

Använd samma kommandon, parametrar, regelnamn och egenskaper på alla tre språk. `New-MyLibraryRule` har ingen `-Database` och läser därför appens vanliga språkval. En sökning med regeln följer språkvalet för sin databas.

```powershell
$regel = New-MyLibraryRule Titel 'OCH' -Join OCH
$regel                          # Visar till exempel Title, OCH, Contains, And
$regel.Field                    # Titel
$regel.Join                     # OCH
Find-MyLibraryTrack -Rule $regel | Select-Object Artist,Titel,Sökväg
```

`Find-MyLibraryTrack` visar alla låtuppgifter i listform. Använd `Format-Table` sist i kommandot för en kortare tabell. Vid vidare bearbetning används resultatobjekten direkt. `Select-Object` och `ConvertTo-Json` arbetar med de ursprungliga egenskaperna. Söktext, taggar, filnamn, sökvägar, SQL och parametervärden översätts aldrig.

Distribuera [manifestet](PowerShell/MyLibrary.psd1), [modulen](PowerShell/MyLibrary.psm1), [meddelandena](PowerShell/Messages.psd1) och [formateringsvyerna](PowerShell/MyLibrary.format.ps1xml) tillsammans i mappen `PowerShell` under programmappen.

## Välj kommando

| Uppgift | Kommando | Utdata |
|---|---|---|
| Lista registrerade fysiska bibliotek | `Get-MyLibraryRoot [-Database <fil>]` | Ett objekt per rot med `Name` och `Path`, även för tomma bibliotek. |
| Hitta filer | `Find-MyLibraryTrack [-Text <sträng>] [-Rule <object[]>] [-Library <namn eller sökväg>] [-VirtualFolderId <id>] [-Folder <mapp>] [-NoRecurse] [-Database <fil>]` | Ett PowerShell-objekt per matchande fil |
| Inspektera eller förklara SQL | `New-MyLibraryQuery [-Text <sträng>] [-Rule <object[]>] [-Library <namn eller sökväg>] [-VirtualFolderId <id>] [-Folder <mapp>] [-NoRecurse] [-Database <fil>]` | Ett objekt med `Sql` och `Parameters`. Ett specifikt biblioteksval slås upp i indexet. Övriga frågor kan byggas utan databas. |
| Skapa ett avancerat söksteg | `New-MyLibraryRule -Field <fält> -Value <sträng> [-Mode <läge>] [-Join <operator>]` | Ett objekt med `Field`, `Value`, `Mode` och `Join` |

## Skriv ID3-taggar

`Set-MyLibraryTag` skriver ett fält på en eller flera indexerade MP3- eller AIF-filer och uppdaterar SQLite. Ange `-Path` eller skicka träffar från `Find-MyLibraryTrack` via pipeline. Kommandot returnerar `Path`, `Field`, `Before` och `After` per sparad fil. `-Database` väljer index. Använd `-WhatIf` för att visa vilka filer kommandot skulle ändra.

```powershell
Find-MyLibraryTrack -Rule (New-MyLibraryRule Genre 'Hosue' -Mode 'Är exakt') |
    Set-MyLibraryTag -Field Genre -Value 'House' -WhatIf
Set-MyLibraryTag -Path 'D:\Musik\Låt.aif' -Field Genre -Value 'House / Disco'
```

Fälten är Artist, Titel, Album, Albumartist, Kommentar, År, Genre, Spårnummer, Disknummer, Kompositör, BPM, Key och Energi. Värdet ersätter hela fältet. Använd exakt ` / ` mellan flera värden och `-Value ''` för att tömma fältet. Energi accepterar 1–10 eller tomt. WAV är skrivskyddat för taggredigering.

## Välj bibliotek

```powershell
Get-MyLibraryRoot | Format-Table Name, Path
Find-MyLibraryTrack -Library Alla -Text '"2 Unlimited"'
Find-MyLibraryTrack -Library 'DJ Library' -Rule (New-MyLibraryRule Genre House)
New-MyLibraryQuery -Library 'C:\Musik' -Text 'Alice'
```

Utelämnat `-Library` och `-Library Alla` ger samma urval. Ett specifikt bibliotek anges med visningsnamn eller registrerad sökväg. Vid lika namn, eller om biblioteket heter Alla, använd `Path`. Varje fil tillhör sin närmaste registrerade rot. Med `-Library` kan `-Folder` begränsa sökningen ytterligare och `-NoRecurse` väljer enbart filer direkt i den angivna mappen eller roten. Ett okänt bibliotek ger fel. Vid en alternativ databas hämtas visningsnamnen från `settings.json` bredvid databasen. Utan ett eget visningsnamn används sökvägen.

## Egna virtuella bibliotek och mappar

```powershell
$set = New-MyLibraryVirtualFolder -Name 'Pump up the jam'
$intro = New-MyLibraryVirtualFolder -Name 'Intro' -ParentId $set.Id
$spår = @(Find-MyLibraryTrack -Text '"2 Unlimited"')
if ($spår.Count) { Add-MyLibraryVirtualTrack -Id $intro.Id -Path $spår.Sökväg }
Get-MyLibraryVirtualFolder | Format-Table Id, ParentId, Name, Links, Children
Find-MyLibraryTrack -VirtualFolderId $set.Id
```

Utelämna `-ParentId` för en biblioteksrot. `Links` och `Children` räknar direkta länkar respektive barn. Använd nodens stabila `Id` även efter namnbyte och flytt. `-NoRecurse` begränsar sökning till direkta fillänkar. Samma urval fungerar med `New-MyLibraryQuery` och alla kommandon accepterar `-Database`.

| Åtgärd | Kommando |
|---|---|
| Byt namn | `Rename-MyLibraryVirtualFolder -Id $intro.Id -Name 'Warmup'` |
| Flytta en egen mapp eller biblioteksrot med alla barn | `Move-MyLibraryVirtualFolder -Id $intro.Id -ParentId $mål.Id` |
| Ta bort direkta fillänkar | `Remove-MyLibraryVirtualTrack -Id $intro.Id -Path $spår.Sökväg` |
| Ta bort en egen mapp eller ett eget bibliotek | `Remove-MyLibraryVirtualFolder -Id $set.Id -Recurse` |
| Avregistrera ett fysiskt bibliotek | `Remove-MyLibraryRoot -Library 'DJ Library'` |

En tom egen mapp tas bort direkt. För ett underträd krävs `-Recurse`. `-WhatIf` förhandsvisar en borttagning och `-Force` hoppar över innehållsfrågan för egna mappar. Musikfilerna ligger kvar. Tryck F5 i en öppen MyLibrary-instans för att se modulens ändringar i trädet.

## Enkel sökning och urval

```powershell
$spår = @(Find-MyLibraryTrack -Text 'Bob & Alice' -ErrorAction Stop)
$spår | Select-Object Artist, Titel, Sökväg
```

- **Text.** Enkel sökning använder det gemensamma fältet `Alla vanliga`, byggt av filnamn, artist, titel och album. Alla sökdelar ska förekomma. De kan ligga i olika fält och i valfri ordning. En delsträng räcker, så `natt` träffar även `Sommarnatt`.
- **Frassökning.** `Find-MyLibraryTrack '"2 Unlimited"'` söker frasen inom ett enskilt vanligt fält. Citattecken fungerar också i regler med läget Innehåller. Fria ord och flera fraser kan kombineras.
- **Artistvarianter.** Vid normalisering behandlas fristående `feat`, `feat.`, `featuring`, `ft`, `ft.`, `x` och `&` som avskiljare. Exemplet kan därför träffa artisten `Alice ft. Bob`. Sökningen normaliserar skiftläge och skiljetecken. Bokstäverna i exempelvis `å` och `a` förblir olika. Består sökningen enbart av en avskiljare används reservmatchning för själva termen. Resultaten visar taggarnas ursprungliga text.
- **Omfattning.** Utan `-Library` och `-Folder` söker modulen i hela indexet, oberoende av vald mapp i appen. Med `-Folder` ingår undermappar som standard. Lägg till `-NoRecurse` för endast den angivna mappen. Ange mappens sökväg på disk även när roten har ett eget visningsnamn i trädet. Relativa sökvägar utgår från PowerShell-sessionens aktuella katalog.
- **Databas.** `Find-MyLibraryTrack` öppnar normalt `%LOCALAPPDATA%\MyLibrary\library.sqlite` för läsning. Ange `-Database` för ett annat MyLibrary-index. Ett anrop utan text eller regler returnerar alla filer inom vald omfattning.

## Avancerad sökning

I appen motsvarar **Villkor** parametern `-Join`, **Fält** motsvarar `-Field`, **Jämförelse** motsvarar `-Mode` och sökvärdet anges med `-Value`. Använd samma regler med `New-MyLibraryQuery` för att se SQL och `Find-MyLibraryTrack` för att få träffar.

Textfält är `Alla vanliga`, `Filnamn`, `Artist`, `Titel`, `Album`, `Albumartist`, `Kommentar`, `År`, `Genre`, `Spårnummer`, `Disknummer`, `Kompositör`, `BPM`, `Key` och `Energi`.

| `-Mode` | Matchning |
|---|---|
| `Innehåller` (standard) | Alla sökdelar förekommer som delsträngar i valt fält. |
| `Innehåller inte` | Utesluter träffar på hela motsvarande `Innehåller`-villkor, inklusive citerade fraser. |
| `Är exakt` | Hela det normaliserade fältet är lika med det normaliserade sökvärdet. |
| `Börjar med` | Det normaliserade fältet börjar med sökvärdet i angiven ordning. |

`Sökväg` och `Läsfel` har också textlägen. En sökväg jämförs som en sammanhängande sträng med bevarade skiljetecken och utan hänsyn till skiftläge. För `År`, `Spårnummer`, `Disknummer`, `BPM` och `Energi` finns dessutom `Större än` och `Mindre än` för numeriska jämförelser.

### Tomma och ifyllda fält

Välj ett enskilt fält och ange `TOM`, `NULL`, `''`, `""` eller `$null`. PowerShell tolkar båda citatteckensparen som en tom sträng. Modulen översätter den och `$null` till sökmotorns `TOM`. Även bokstavliga citatteckenspar som `'""'` fungerar. Ett värde med enbart blanksteg avvisas.

- `Innehåller` och `Är exakt` hittar saknade värden, tom text och fält med enbart vanliga mellanslag. Okänd längd räknas som tom, medan noll sekunder är ett värde.
- `Innehåller inte` hittar ifyllda textfält. Använd `-Join INTE` med `Är exakt` för ifyllda datum, storlekar och längder.
- I `Alla vanliga` och i snabbsökningen är `Tom` ett vanligt sökord. Använd ett enskilt fält för tomsökning.

```powershell
# Låtar utan år men med en ifylld genre
$regler = @(
    New-MyLibraryRule År '' -Mode 'Är exakt'
    New-MyLibraryRule Genre TOM -Mode 'Innehåller inte'
)
Find-MyLibraryTrack -Rule $regler | Select-Object Artist, Titel, År, Genre

# Saknat skapandedatum respektive känd längd
Find-MyLibraryTrack -Rule (New-MyLibraryRule Skapad $null)
Find-MyLibraryTrack -Rule (New-MyLibraryRule Längd TOM -Join INTE)
```

### Filstorlek, längd och datum

För följande filfält är standardläget `Är exakt`. Sökningen använder de indexerade värdena.

| Fält | Ytterligare lägen | Värde |
|---|---|---|
| `Storlek` | `Större än`, `Mindre än` | B, kB, MB eller GB i steg om 1 024. Utan enhet gäller MB. Både komma och punkt fungerar. |
| `Längd` | `Större än`, `Mindre än` | Sekunder, m:ss eller h:mm:ss. Okänd längd utelämnas. |
| `Skapad`, `Ändrad` | `Nyare än`, `Äldre än` | Datum i formatet ÅÅÅÅ-MM-DD. Exakt matchning avser hela det lokala dygnet. Övriga jämförelser utesluter det dygnet. |

```powershell
$villkor = @(
    New-MyLibraryRule Storlek '10,5 MB' -Mode 'Större än'
    New-MyLibraryRule Ändrad '2026-01-31' -Mode 'Nyare än'
)
Find-MyLibraryTrack -Rule $villkor
```

### Kombinera regler

**Regelordningen styr grupperingen.** Varje nytt steg kombineras med hela det föregående uttrycket. `-Join` tar `OCH` (standard), `ELLER` eller `INTE`. Första steget med `INTE` utesluter träffar ur hela urvalet. I senare steg betyder `INTE` att hela det tidigare resultatet kombineras med det omvända villkoret genom OCH. Exempelvis ger `New-MyLibraryRule Titel Remix -Join INTE` samma urval som `New-MyLibraryRule Titel Remix -Mode 'Innehåller inte'`. I samma steg tar de två negationerna ut varandra. Reglerna `A`, `ELLER B`, `OCH C` betyder `((A ELLER B) OCH C)`. Om även `-Text` anges läggs textvillkoret sist med `OCH`.

Följande exempel söker efter titlar som innehåller ”natt” och som antingen har artisten ”Alice” eller utgivningsåret 2025. Samma argument används för att visa SQL och hämta träffarna.

```powershell
$regler = @(
    New-MyLibraryRule -Field Artist -Value 'Alice' -Mode 'Är exakt'
    New-MyLibraryRule -Field År -Value '2025' -Mode 'Är exakt' -Join ELLER
    New-MyLibraryRule -Field Titel -Value 'natt' -Join OCH
)
$filter = @{ Rule = $regler; Folder = 'C:\Musik' }

$fråga = New-MyLibraryQuery @filter
$fråga.Sql
$fråga.Parameters | ConvertTo-Json -Compress
$spår = @(Find-MyLibraryTrack @filter -ErrorAction Stop)
```

`Parameters` har egenskaper med namn som `$p0`, `$dir` och `$prefix` när respektive värde behövs. Läs exempelvis första sökparametern med `$fråga.Parameters.'$p0'`. Behåll SQL och parametervärden åtskilda. Vissa frågor använder SQLite-funktionerna `norm()`, `words()`, `fold()` och `phrase()` som MyLibrary registrerar på sin anslutning. Biblioteksurval använder också `under_root()`. För att köra frågan via modulens publika gränssnitt, skicka samma sökargument till `Find-MyLibraryTrack`.

## Spårimport och filutbyte

För att länka en lista med artist, titel och mix till ett befintligt eget bibliotek använder du projektets [importskript](../Snippets/Import-ScreenshotTracks.ps1). Följande exempel kör en förhandsgranskning från projektroten med Dropbox som fysisk källa.

```powershell
.\Snippets\Import-ScreenshotTracks.ps1 -JsonPath '.\Snippets\90s Eurodance.json' -SourceLibrary 'Dropbox' -VirtualLibrary '90s Eurodance' -Preview
```

Kör samma anrop utan `-Preview` för att lägga till bekräftade träffar. `Find-MyLibraryTrack -VirtualFolderId` läser indexerade filer i ett eget bibliotek. I appen kan samma bibliotek exporteras till M3U, CSV eller en mapp med musikfiler. [Exportformat och hantering av döda länkar](../Doc/Anvandarhandbok.md#exportera-ett-virtuellt-bibliotek)

## Resultat och felhantering

Varje träff har egenskaperna `Filnamn`, `Artist`, `Titel`, `Album`, `År`, `Genre`, `Kommentar`, `Albumartist`, `Spårnummer`, `Disknummer`, `Kompositör`, `BPM`, `Key`, `Energi`, `Sökväg` och `Läsfel`. Dessutom får du `Storlek` i byte, `Längd` i sekunder samt `Skapad` och `Ändrad` som lokala datum i formatet `ÅÅÅÅ-MM-DD`. Saknade filuppgifter och okänd längd returneras som `$null`. När du använder storleken i en ny regel, ange enheten B eftersom ett tal utan enhet tolkas som MB. Standardordningen är artist, titel och filnamn. Använd `Sökväg` för att identifiera filen. `Läsfel` beskriver ett eventuellt fel när appen läste just den filen.

Samla resultatet med `@(...)` för att få en array även vid noll eller en träff. Ett lyckat anrop med noll träffar ger en tom array. Hantera exekveringsfel separat med `-ErrorAction Stop` och `try/catch`. Vid laddningsfel, kontrollera att `MyLibrary.exe` finns i mappen ovanför `PowerShell`. Vid databasfel, kontrollera sökvägen och att appen har skapat indexet för den aktuella Windows-användaren.
