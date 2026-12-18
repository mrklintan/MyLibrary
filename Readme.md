# MyLibrary

MyLibrary är ett Windows-program för att söka och redigera ID3-taggar i en lokal samling av `.mp3`- och `.aif`-filer. WAV-filer indexeras också, med filnamnet utan filändelse som titel. Ett SQLite-index gör biblioteket sökbart direkt vid nästa start. När du sparar en tagg ändras både musikfilen och indexet.

Appen startar på engelska. Välj **View → Settings… → Appearance → Language** för att byta till **Svenska** eller **Español**. PowerShell-modulen följer språkvalet för visningstexter.

## Funktioner

- Sök efter taggar och sökväg.
- Exportera sökresultat till M3U, CSV eller en mapp med musikfiler.
- Redigera taggar för en eller flera låtar samtidigt och ångra hela ändringen i ett steg.
- Döp om filer med mallar och läs taggar från filnamn med mallar eller reguljära uttryck.
- Hitta och granska dubbletter.
- Lyssna på låtar i den inbyggda spelaren eller i Windows standardspelare.
- Öppna hela musikmappar i **QuickPlay** direkt från biblioteket.
- Skapa DJ-set, spellistor och virtuella bibliotek.
- Sök och redigera taggar från PowerShell.

## Kom igång

Ladda ner zip-filen för Windows x64 från [senaste releasen](https://github.com/mrklintan/MyLibrary/releases/latest). Packa upp hela filen och starta `MyLibrary.exe`. Behåll de tre HTML-handböckerna och mappen `PowerShell` bredvid programmet. QuickPlay är ett valfritt tillägg som distribueras separat.

Markera låtar och tryck **Ctrl+Shift+E** för att redigera flera taggar. **F2** redigerar en enskild cell.

### Installera verktyg och bygg en release

1. Klona repot:
   ```powershell
   git clone https://github.com/mrklintan/MyLibrary
   cd MyLibrary
   ```
2. Installera BASS (`src\Core\Audio\bass.dll`), som inte ingår i git:
   ```powershell
   .\Snippets\Install-Bass.ps1
   ```
3. Installera .NET 10 SDK och PowerShell 7 med WinGet. Modultesterna kräver även Windows PowerShell 5.1, som ingår i Windows 10 och 11, och Python 3 i `PATH`. Kör bara raderna för de verktyg du saknar.

   ```powershell
   winget install --id Microsoft.DotNet.SDK.10 --exact --source winget
   winget install --id Microsoft.PowerShell --exact --source winget
   winget install --id Python.Python.3.13 --exact --source winget
   ```

   **Om du nyss installerat Python, stäng hela Windows Terminal eller Kommandotolken (cmd) och starta den igen** så att den läser in uppdaterad `PATH`. Gå tillbaka till projektmappen och kontrollera att `python --version` visar Python 3 innan du fortsätter.

4. Följ [releaseskillen](.agents/skills/mylibrary-release/SKILL.md) för en verifierad lokal release. Bygg- och teststeget körs från projektroten.
   ```powershell
   pwsh -NoProfile -File .agents/skills/mylibrary-release/release.ps1
   ```
5. Öppna `Release\MyLibrary.exe`. Exe-filen kräver inte installerat .NET. Behåll undermapparna `PowerShell` och `QuickPlay` bredvid den.
6. Välj **Bibliotek → Lägg till mapp** och välj din musikmapp.
7. Klicka på en mapp i trädet och skriv i sökrutan. Tryck **F2** i en taggcell för att redigera och **Enter** för att spara.

Du kan även bygga sökningar i flera steg, flytta och döpa om filer från listan, organisera låtar i egna virtuella bibliotek, spara sökresultat som virtuella mappar, granska dublettgrupper, öppna en mapp i QuickPlay och söka från PowerShell.

## Exportera eller reparera ett bibliotek

Högerklicka på ett virtuellt bibliotek eller en sparad sökning och välj **Exportera**. Välj **M3U-spellista** för uppspelning från de befintliga sökvägarna, **CSV med taggar** för en spårlista eller **Kopiera till mapp** för att samla musikfilerna i en enda katalog. [Export i användarhandboken](Doc/Anvandarhandbok.md#exportera-ett-virtuellt-bibliotek)

Om en musikfil har försvunnit från ett eget virtuellt bibliotek, dubbelklicka på **[Död länk]**. Välj ett fysiskt bibliotek och förhandsgranska ersättningsfilerna. [Reparera en fillänk](Doc/Anvandarhandbok.md#reparera-en-död-fillänk)

## Dokumentation

| Jag vill … | Börja här |
|---|---|
| Komma igång med appen och DJ-set | [English](Doc/handbook_en.html) · [Español](Doc/Manual_es.html) · [Svenska](Doc/Handbok_sv.html) |
| Detaljer om kortkommandon, kolumner eller felsökning | [Utförlig handbok](Doc/Anvandarhandbok.md) |
| Söka i biblioteket från ett skript | [PowerShell-referens och exempel](src/MyLibrary_psd1.md) |
| Förstå hur koden hänger ihop och hitta en funktion | [Kodkarta med dataflöden och filregister](Doc/Kodkarta.md) |
| Arbeta i projektet som AI-agent | [Projektinstruktioner](AGENTS.md) |

## Bygg från källkod

Källkoden ligger i `src`, dokumentationen i `Doc` och den senaste releasen i `Release`. Kör från projektroten på Windows med .NET 10 SDK eller en kompatibel senare SDK.

Installera BASS enligt [Kom igång](#kom-igång) och bygg sedan:

```powershell
dotnet build src/MyLibrary.csproj
```

Vid utveckling väljer du testgrupper efter vad som ändrats. Vid release kör du hela kontrollprogrammet och båda PowerShell-kontrollerna. Kommandon och gruppindelning finns i [testskillen](.agents/skills/mylibrary-test/SKILL.md).

Releasen byggs med [release.ps1](.agents/skills/mylibrary-release/release.ps1) och debugbygget med [debug.ps1](.agents/skills/mylibrary-debug/debug.ps1). Publiceringen inkluderar PowerShell-modulen. QuickPlay byggs från sitt eget projekt och distribueras separat i `Release\QuickPlay`. Den katalogen behövs när MyLibrary ska starta spelaren. Byggberoenden och paketversioner finns i [MyLibrary.csproj](src/MyLibrary.csproj).
