---
name: mylibrary-handbok
description: Skapa eller uppdatera MyLibrarys språkvalda HTML-handbok och dess skärmbilder vid UI-ändring eller release.
---

# Användarhandbok för MyLibrary

Välj språk med `-Language sv` (standard för skriptet), `en` eller `es`. Filerna heter `Doc/Handbok_sv.html`, `Doc/handbook_en.html` och `Doc/Manual_es.html`. Varje språk har sin egen källtext och bildmapp. Ersätt `sv` i sökvägarna nedan med din språkkod.

| Fil | Innehåll | Ändras av |
|---|---|---|
| [`Doc/Handbok/sv/innehall.html`](../../../Doc/Handbok/sv/innehall.html) | Läsbar sida med meny och huvudtext i `<main id="innehall">` | Agenten |
| `Doc/Handbok/sv/bilder/*.png` | Skärmbilder av appens egna fönster | [handbok.ps1](handbok.ps1) |
| [handbok.css](../../../Doc/Handbok/handbok.css) | Gemensam typografi, innehållsmeny samt ljust och mörkt tema | Vid layoutändring |
| [handbok.js](../../../Doc/Handbok/handbok.js) | Mobilmeny och klickbar bildförstoring | Vid ändrat beteende |
| [mall.html](mall.html) | Sidstruktur för fristående HTML | Sällan |

Redigera aldrig genererad HTML för hand. Skriptet skriver bara till Doc. Releaseflödet kopierar de tre handböckerna och verifierar kontrollsummorna. [Anvandarhandbok.md](../../../Doc/Anvandarhandbok.md) är den detaljerade referensen och underlaget. HTML-handboken är den lättlästa versionen för användaren.

## Skriv för en DJ

- Skriv på det valda språket, kortfattat och lättläst. Använd en överblick, sedan en bild och sedan stegen.
- Använd appens exakta UI-texter i fetstil. Kontrollera varje text mot `src/Shell` (XAML och `.cs`), till exempel med `Select-String`. Beskriv bara beteenden som finns i koden eller i Anvandarhandbok.md.
- Var tydlig med vad som ändrar riktiga filer. En virtuell mapp innehåller länkar till filer, men taggredigering, namnbyte och flytt ändrar filerna på disken.
- **Sök dubletter** har tre steg. Steg 1 väljer källa och fält. Steg 2 slutar med att resultatet sparas som en virtuell mapp. Steg 3, `#dubletter-steg3`, beskriver **Öppna dubletter…** med bilderna `dubletter-granska.png` och `dubletter-markera.png`: lyssna, markera, Sök och markera (exempel Fält Filnamn, `copy.`), Ångra markering, Till papperskorgen och Stäng.
- I Fördjupning under Camelot Wheel kommer hjulet (`CamelotWheel-Official.webp`) före tabellen (`Camelot-Wheel-Chart.webp`). Varje bild ska ha en egen alt-text och bildtext.
- För externa källor, till exempel Mixed In Key: sammanfatta med egna ord och ange källa och länk i `<p class="source">`. Kopiera inte stycken.

## Godkänd formgivning

- Utgå från den svenska sidans struktur och behåll avsnittens id:n mellan språk. Översätt även sidtitel, meny, bildlänkar, alt-texter och bildtexter. Håll källans statiska meny i samma ordning som rubrikerna. Den ska fungera även när sidan öppnas direkt från disken utan JavaScript.
- Källan länkar till `../handbok.css` och `../handbok.js`. Sidan följer systemets tema. Alla skärmbilder visar appens mörka tema i båda lägena. Återanvänd befintliga bilder för layoutändringar. Ändra bara pixelbredden i HTML och behåll proportionerna.
- Använd 340–410 pixlar för små dialoger och 460–540 för breda vyer. Följ motsvarande svenska bild. Sätt samma sökväg i länken och bilden. Exempel för huvudfönstret

  ```html
  <figure><a class="zoom" href="bilder/oversikt.png" title="Förstora bild"><img width="520" src="bilder/oversikt.png" alt="Huvudfönstret med bibliotek och spelare"></a><figcaption>Huvudfönstret i mörkt tema.</figcaption></figure>
  ```

## Steg

1. **Jämför.** Gå igenom `innehall.html` mot aktuella UI-texter och beteenden. Uppdatera texten.
2. **Bilder.** Kör skriptet i projektroten när UI:t har ändrats eller när bilder saknas:
   ```powershell
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1 -Language sv -CaptureOnly -Exe "$PWD\src\bin\Release\net10.0-windows\MyLibrary.exe"
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1 -Language sv -Only djset -CaptureOnly -Exe "$PWD\src\bin\Release\net10.0-windows\MyLibrary.exe"
   powershell -NoProfile -File .agents/skills/mylibrary-handbok/handbok.ps1 -Language sv -SkipCapture    # bara bygg
   ```
3. **Kontrollera text mot bild i samtliga språkversioner.** Gör alltid denna visuella kontroll för svenska, engelska, spanska och eventuella tillkommande språk, även vid ändring av ett enda språk, vid release och när bilder återanvänds med `-SkipCapture`.
   - Gå igenom varje bild i varje språks `Doc/Handbok/<språk>/innehall.html`, inklusive gemensamma illustrationer. Öppna bilden i läsbar storlek och jämför den med avsnittets brödtext, instruktioner, exempel, bildtext och alt-text på samma språk.
   - Kontrollera synliga menyval och knapptexter, markerade alternativ, namn, sökvillkor, datum, enheter och antal. Om bilden visar ZipDJ ska det tillhörande exemplet använda ZipDJ. Skilj på det som syns i bilden och det som händer i nästa steg.
   - Rätta avvikelser i varje berörd källtext och kontrollera igen. Om bilden är inaktuell, behåll korrekt information om appen och uppdatera bilden när uppdraget tillåter det. Redovisa kvarstående avvikelser.
4. **Bygg.** Bygg om varje ändrad språkversion. Använd `-SkipCapture` för befintliga bilder. Skriptet hämtar huvudtexten ur `main`, bygger menyn från h2/h3 och bäddar in gemensam CSS, JavaScript och originalbilder i en fristående HTML-fil. Lägg inga skript eller externa resurser i huvudtexten.
5. **Verifiera.** Kontrollera både källsidan och offlinefilen i en webbläsare. Prova ljus och mörk bakgrund, smal och bred vy, meny och ankarlänkar. Kontrollera att bilderna avkodas, att klick eller Enter förstorar och att Esc, stängknappen eller ett klick stänger bilden. Fokus ska återgå till bildlänken.
6. **Redovisa resultatet per språk.** Ange antal visuellt granskade bilder av totalt antal, rättningar och eventuella hinder. Markera kontrollen som klar först när alla bilder har jämförts med texten i alla språkversioner. Automatiska fil- och länkkontroller ersätter inte den visuella granskningen.

## Säkerhet vid fångst

Skriptet kör `Release\MyLibrary.exe` med `--data-directory` (eller det bygge som anges med `-Exe`) mot en tillfällig kopia av `%LOCALAPPDATA%\MyLibrary`. Välj vid behov en separat testkälla med `-Data`. Skriptet sätter `UiLanguage` i kopian och hämtar fönsternamn och kommandon från `src/Shell/Localization/Strings*.resx`. Det kontrollerar efteråt med hash att originaldatan är oförändrad och tar bort kopian. Det fångar bara appens egna fönster med PrintWindow, aldrig hela skärmen, och skickar inga globala tangenttryck. Utöka det inte med flöden som skriver till musikfilerna, till exempel **Verkställ** i Genre Cleanup eller att spara en cell.

## Egenheter i skriptet

- UI Automation fungerar bara i Windows PowerShell 5.1. Startas skriptet från PowerShell 7 startar det om sig självt i 5.1.
- Menyer öppnas med tangentmeddelanden till appens eget fönster. Popup-menyer fångas på en gemensam yta med fönstret, så att menyer som sticker ut syns.
- Ägda dialoger, till exempel Sök dubletter och Sök och markera dubletter, ligger i UIA under sin ägare, ibland i flera nivåer. `Window-Of` söker därför bland alla underliggande fönster.
- Genre Cleanup öppnas maximerad. Skriptet återställer fönstret och ändrar storleken till 1600×800, eftersom verktygsfältet bryts vid mindre bredd.
- Skapa DJ set startar från en låt med genren **House**. Scenen filtrerar det första biblioteket med den avancerade regeln Genre Innehåller House och provar de första träffarna tills en låt ger förslag. Sökresultatet syns då i bilden.
- Granska dubletter (`dubletter-granska`) öppnar användarens sparade dublettsökning **'Dublett sök 2026-12-09'** i datakopian via **Öppna dubletter…**, utan ny sökning. Bilden visar **Sök och markera…** med Fält **Filnamn** och söktexten `copy.`: listrutorna väljs med UIA som en användare gör, Förhandsgranska ger `dubletter-markera.png` och Verkställ ger `dubletter-granska.png` med markerade kopior. Kopiorna är redan markerade i den sparade sökningen, så scenen tar först bort markeringen med **Ta bort markering** för att förhandsgranskningen inte ska bli tom. Markeringar sparas bara i kopian. Papperskorgen används aldrig. Ange en annan sparad sökning med `-DuplicateView` eller använd en separat testkopia med tre grupper som innehåller märkta `Copy.`-filer.
- Scenerna finns i tabellen `$scenes`. Lägg till en ny scen där och referera bilden från `innehall.html`.
