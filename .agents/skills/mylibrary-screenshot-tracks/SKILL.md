---
name: mylibrary-screenshot-tracks
description: Läs artist, titel och mix från en skärmdump av en låtlista, sök spåren i MyLibrary och länka träffar till ett valfritt virtuellt bibliotek.
---

Använd den bifogade skärmdumpen eller annan källa. Om den saknas, be om den. Om användaren inte redan angett om träffarna ska länkas, lista befintliga rötter med `Get-MyLibraryVirtualFolder` från projektets publicerade modul (`Release\PowerShell\MyLibrary.psd1`) och erbjud **Endast sök** samt de virtuella biblioteken som val. Låt användaren välja ett annat källbibliotek om det anges. Standardkällan är hela den fysiska Dropbox-mappen inklusive underbibliotek.

Skriv en UTF-8-JSON-array i bildens ordning med `artist`, `title` och valfritt `mix`. Bevara versioner, skiljetecken och medverkande. Markera en avklippt version med … och gissa inte slutet. För flera bilder av samma lista, ta med varje synlig inspelning en gång.

Kör projektets `Snippets/Import-ScreenshotTracks.ps1 -JsonPath <fil>` från MyLibrary. Utan mål ger detta en sökrapport. Med ett valt mål, använd `-VirtualLibrary <namn> -Preview` för att kontrollera matchningen och kör sedan utan `-Preview` för att länka bekräftade träffar. Skriptet hämtar befintliga länkar även i undermappar och jämför artist, titel och version. Granska avvikande titlar mot filnamn och album för EP-spår. Redovisa osäkra och saknade spår separat. Verifiera de nya länkarna med `Find-MyLibraryTrack -VirtualFolderId` och lämna en länk till JSON-filen.
