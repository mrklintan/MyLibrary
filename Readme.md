# MyLibrary

MyLibrary är ett Windows-program för att söka och redigera ID3-taggar i en lokal samling av `.mp3`- och `.aif`-filer. WAV-filer indexeras också, med filnamnet utan filändelse som titel. Ett SQLite-index gör biblioteket sökbart direkt vid nästa start. När du sparar en tagg ändras både musikfilen och indexet.

## Kom igång

1. Öppna `Release\MyLibrary.exe` på en Windows x64-dator med .NET 10 Desktop Runtime. Behåll releasemappens struktur.
2. Välj **Bibliotek → Lägg till mapp** och välj din musikmapp.
3. Klicka på en mapp i trädet och skriv i sökrutan. Tryck **F2** i en taggcell för att redigera och **Enter** för att spara.

Du kan även bygga sökningar i flera steg, flytta och döpa om filer från listan, organisera låtar i egna virtuella bibliotek, spara sökresultat som virtuella mappar, granska dublettgrupper, öppna en mapp i QuickPlay och söka från PowerShell.

## Exportera eller reparera ett bibliotek

Högerklicka på ett virtuellt bibliotek eller en sparad sökning och välj **Exportera**. Välj **M3U-spellista** för uppspelning från de befintliga sökvägarna, **CSV med taggar** för en spårlista eller **Kopiera till mapp** för att samla musikfilerna i en enda katalog. [Export i användarhandboken](Doc/Anvandarhandbok.md#exportera-ett-virtuellt-bibliotek)

Om en musikfil har försvunnit från ett eget virtuellt bibliotek, dubbelklicka på **[Död länk]**. Välj ett fysiskt bibliotek och förhandsgranska ersättningsfilerna. [Reparera en fillänk](Doc/Anvandarhandbok.md#reparera-en-död-fillänk)

## Dokumentation

| Jag vill … | Börja här |
|---|---|
| Använda biblioteket, förstå kortkommandon eller lösa ett problem | [Användarhandbok](Doc/Anvandarhandbok.md) |
| Söka i biblioteket från ett skript | [PowerShell-referens och exempel](MyLibrary_psd1.md) |
| Förstå hur koden hänger ihop och hitta en funktion | [Kodkarta med dataflöden och filregister](Doc/Kodkarta.md) |
| Arbeta i projektet som AI-agent | [Projektinstruktioner](Agents.md) |

## Bygg från källkod

Kör från projektroten på Windows med .NET 10 SDK eller en kompatibel senare SDK.

```powershell
dotnet build MyLibrary.csproj
```

Vid utveckling väljer du testgrupper efter vad som ändrats. Vid release kör du hela kontrollprogrammet och båda PowerShell-kontrollerna. Kommandon och gruppindelning finns i [Bygg- och testinstruktionerna](Agents.md).

Publiceringen inkluderar PowerShell-modulen. QuickPlay byggs från sitt eget projekt och distribueras separat i `Release\QuickPlay`. Den katalogen behövs när MyLibrary ska starta spelaren. Byggberoenden och paketversioner finns i [MyLibrary.csproj](MyLibrary.csproj).
