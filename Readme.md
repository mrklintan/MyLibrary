# MyLibrary

MyLibrary är ett Windows-program för att söka och redigera ID3-taggar i en lokal samling av `.mp3`- och `.aif`-filer. WAV-filer indexeras också, med filnamnet utan filändelse som titel. Ett SQLite-index gör biblioteket sökbart direkt vid nästa start. När du sparar en tagg ändras både musikfilen och indexet.

## Kom igång

1. Klona repot:
   ```powershell
   git clone https://github.com/Michael-Klinteberg_avevaemu/MyLibrary
   cd MyLibrary
   ```
2. Installera BASS (`src\Core\Audio\bass.dll`), som inte ingår i git:
   ```powershell
   .\Snippets\Install-Bass.ps1
   ```
3. Öppna mappen i Copilot. I Copilot-appen lägger du till den klonade mappen som projekt. I Copilot CLI kör du `copilot` i repomappen.
4. Bygg releasen med skillen `mylibrary-release`. I appen skriver du prompten `Bygg release med skillen mylibrary-release`. I CLI:
   ```powershell
   copilot -i "Bygg release med skillen mylibrary-release"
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
| Komma igång med appen och DJ-set | [Användarhandbok (HTML)](Doc/Handbok.html) |
| Detaljer om kortkommandon, kolumner eller felsökning | [Utförlig handbok](Doc/Anvandarhandbok.md) |
| Söka i biblioteket från ett skript | [PowerShell-referens och exempel](src/MyLibrary_psd1.md) |
| Förstå hur koden hänger ihop och hitta en funktion | [Kodkarta med dataflöden och filregister](Doc/Kodkarta.md) |
| Arbeta i projektet som AI-agent | [Projektinstruktioner](Agents.md) |

## Bygg från källkod

Källkoden ligger i `src`, dokumentationen i `Doc` och den senaste releasen i `Release`. Kör från projektroten på Windows med .NET 10 SDK eller en kompatibel senare SDK.

Installera BASS enligt [Kom igång](#kom-igång) och bygg sedan:

```powershell
dotnet build src/MyLibrary.csproj
```

Vid utveckling väljer du testgrupper efter vad som ändrats. Vid release kör du hela kontrollprogrammet och båda PowerShell-kontrollerna. Kommandon och gruppindelning finns i [Bygg- och testinstruktionerna](Agents.md).

Releasen byggs med [release.ps1](.agents/skills/mylibrary-release/release.ps1) och debugbygget med [debug.ps1](.agents/skills/mylibrary-debug/debug.ps1). Publiceringen inkluderar PowerShell-modulen. QuickPlay byggs från sitt eget projekt och distribueras separat i `Release\QuickPlay`. Den katalogen behövs när MyLibrary ska starta spelaren. Byggberoenden och paketversioner finns i [MyLibrary.csproj](src/MyLibrary.csproj).
