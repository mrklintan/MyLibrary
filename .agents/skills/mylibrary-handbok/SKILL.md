---
name: mylibrary-handbok
description: Skriv eller uppdatera MyLibrarys användarhandbok Doc\Handbok.html, en fristående HTML på svenska för DJ:ar med riktiga skärmbilder från Release\MyLibrary.exe inbäddade som base64. Använd när handboken ska skapas, uppdateras efter UI-ändringar, få nya skärmbilder eller kontrolleras inför en release, även när användaren bara säger "handboken", "manualen" eller "skärmbilderna i dokumentationen".
---

# Användarhandbok för MyLibrary

Handboken är `Doc\Handbok.html`. Den byggs från tre delar:

| Fil | Innehåll | Ändras av |
|---|---|---|
| [`Doc/Handbok/innehall.html`](../../../Doc/Handbok/innehall.html) | Texten, med `<h2 id>`/`<h3 id>` och `<img src="bilder/x.png">` | Agenten |
| `Doc/Handbok/bilder/*.png` | Skärmbilder av appens egna fönster | [handbok.ps1](handbok.ps1) |
| [mall.html](mall.html) | CSS, innehållsförteckning till vänster, ljust/mörkt läge | Sällan |

Redigera aldrig `Doc\Handbok.html` för hand, eftersom skriptet skriver över den. När `Release\` finns kopierar skriptet den byggda handboken till `Release\Handbok.html`, så releasen alltid har den senaste versionen. [Anvandarhandbok.md](../../../Doc/Anvandarhandbok.md) är den detaljerade referensen och underlaget. HTML-handboken är den lättlästa versionen för användaren.

## Skriv för en DJ

- Skriv på svenska, kortfattat och lättläst. Använd en överblick, sedan en bild och sedan stegen.
- Använd appens exakta UI-texter i fetstil. Kontrollera varje text mot `src/Shell` (XAML och `.cs`), till exempel med `Select-String`. Beskriv bara beteenden som finns i koden eller i Anvandarhandbok.md.
- Var tydlig med vad som ändrar riktiga filer. En virtuell mapp innehåller länkar till filer, men taggredigering, namnbyte och flytt ändrar filerna på disken.
- **Sök dubletter** har tre steg. Steg 1 väljer källa och fält. Steg 2 slutar med att resultatet sparas som en virtuell mapp. Steg 3, `#dubletter-steg3`, beskriver **Öppna dubletter…** med bilderna `dubletter-granska.png` och `dubletter-markera.png`: lyssna, markera, Sök och markera (exempel Fält Filnamn, `copy.`), Ångra markering, Till papperskorgen och Stäng.
- I Fördjupning under Camelot Wheel kommer hjulet (`CamelotWheel-Official.webp`) före tabellen (`Camelot-Wheel-Chart.webp`). Varje bild ska ha en egen alt-text och bildtext.
- För externa källor, till exempel Mixed In Key: sammanfatta med egna ord och ange källa och länk i `<p class="source">`. Kopiera inte stycken.

## Steg

1. **Jämför.** Gå igenom `innehall.html` mot aktuella UI-texter och beteenden. Uppdatera texten.
2. **Bilder.** Kör skriptet i projektroten när UI:t har ändrats eller när bilder saknas:
   ```powershell
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1                 # fånga och bygg
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1 -Only djset -CaptureOnly
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1 -SkipCapture    # bara bygg
   ```
   Granska varje ny bild visuellt innan du bygger.
3. **Bygg.** Skriptet ersätter `{{TOC}}` och `{{CONTENT}}` och bäddar in alla bilder som `data:image/...;base64`. Det avbryter vid dubbla id, trasiga `#`-länkar, saknad alt-text, saknade bilder eller externa resurser (`<script>`, `<link>`, `<iframe>` och `src="http..."`).
4. **Verifiera.** Öppna `Doc\Handbok.html` i en webbläsare. Kontrollera att alla bilder avkodas (`naturalWidth > 0`), att innehållsförteckningen fungerar och att sidan går att läsa vid smal bredd.

## Säkerhet vid fångst

Skriptet kör `Release\MyLibrary.exe` med `--data-directory` mot en tillfällig kopia av `%LOCALAPPDATA%\MyLibrary`. Det kontrollerar efteråt med hash att originaldatan är oförändrad och tar bort kopian. Det fångar bara appens egna fönster med PrintWindow, aldrig hela skärmen, och skickar inga globala tangenttryck. Utöka det inte med flöden som skriver till musikfilerna, till exempel **Verkställ** i Genre Cleanup eller att spara en cell.

## Egenheter i skriptet

- UI Automation fungerar bara i Windows PowerShell 5.1. Startas skriptet från PowerShell 7 startar det om sig självt i 5.1.
- Menyer öppnas med tangentmeddelanden till appens eget fönster. Popup-menyer fångas på en gemensam yta med fönstret, så att menyer som sticker ut syns.
- Ägda dialoger, till exempel Sök dubletter och Sök och markera dubletter, ligger i UIA under sin ägare, ibland i flera nivåer. `Window-Of` söker därför bland alla underliggande fönster.
- Genre Cleanup öppnas maximerad. Skriptet återställer fönstret och ändrar storleken till 1600×800, eftersom verktygsfältet bryts vid mindre bredd.
- Skapa DJ set startar från en låt med genren **House**. Scenen filtrerar det första biblioteket med den avancerade regeln Genre Innehåller House och provar de första träffarna tills en låt ger förslag. Sökresultatet syns då i bilden.
- Granska dubletter (`dubletter-granska`) öppnar användarens sparade dublettsökning **'Dublett sök 2026-12-09'** i datakopian via **Öppna dubletter…**, utan ny sökning. Bilden visar **Sök och markera…** med Fält **Filnamn** och söktexten `copy.`: listrutorna väljs med UIA som en användare gör, Förhandsgranska ger `dubletter-markera.png` och Verkställ ger `dubletter-granska.png` med markerade kopior. Kopiorna är redan markerade i den sparade sökningen, så scenen tar först bort markeringen med **Ta bort markering** för att förhandsgranskningen inte ska bli tom. Markeringar sparas bara i kopian. Papperskorgen används aldrig. Om sökningen saknas, fråga användaren.
- Scenerna finns i tabellen `$scenes`. Lägg till en ny scen där och referera bilden från `innehall.html`.
