---
name: mylibrary-release
description: Bygg en verifierad MyLibrary-release för Windows x64 som en enda exe till Release\. Uppdatera handboken och kodkartan, kör hela C#-sviten och modultesterna i båda PowerShell-värdarna och behåll bara den senaste versionen.
---

# Release av MyLibrary

Releasen hamnar i `C:\Git\MyLibrary\Release` och byggs bara för Windows x64. Mappen innehåller alltid bara den senaste versionen. Skapa ingen GitHub-release, tagg eller push.

## Steg

1. **Dokumenten.** Jämför [handbokens referens](../../../Doc/Anvandarhandbok.md) och [kodkartan](../../../Doc/Kodkarta.md) med den aktuella koden och UI-texterna, och uppdatera dem innan bygget. Kontrollera menynamn, knappar, kortkommandon och dialogtexter i `src/Shell` samt filnamn och anropskedjor i kodkartan. Uppdatera sedan användarhandboken `Doc\Handbok.html` med [handbokens skill](../mylibrary-handbok/SKILL.md). Ta nya skärmbilder efter publiceringen i steg 2 om UI:t har ändrats. Det här steget gör agenten. Skriptet kan inte skriva prosa.
2. **Skriptet.** Kör från projektroten:
   ```powershell
   pwsh -NoProfile -File .agents/skills/mylibrary-release/release.ps1
   ```
   [release.ps1](release.ps1) avbryter vid första fel och gör följande i ordning:
   - Varnar för lokala länkar och sökvägar inom backticks (`src/`, `Doc/`, `.agents/`) som inte finns i `Doc\*.md`, `AGENTS.md`, `Readme.md` och `src\MyLibrary_psd1.md`. Åtgärda varningarna och kör igen.
   - Kör `dotnet run --project src/Checks/Checks.csproj -c Release -- --all`.
   - Publicerar till en temporär mapp och ersätter sedan innehållet i `Release\`. Mappen `Release\QuickPlay` behålls och skriptet varnar om den saknas. `Doc\Handbok.html` kopieras till `Release\Handbok.html` och jämförs med hash.
   - Kör `src/Checks/SearchModule.ps1` mot `Release\PowerShell\MyLibrary.psd1` i både Windows PowerShell 5.1 och PowerShell 7. Kontrollen kräver `python` i PATH.
   - Startar `Release\MyLibrary.exe` med `--data-directory` mot en temporär kopia av användardatan, väntar på huvudfönstret, stänger appen och tar bort kopian.
3. **Rapportera.** Ange vilka dokument som ändrades, eventuella dokumentvarningar, testresultaten och innehållet i `Release\`.

Om användaren undantar ett testområde körs bara de grupper som respekterar avgränsningen. Ange då vad som har verifierats.

## En enda exe – verifierat

Publiceringen använder `-r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded`. Inställningarna finns i skriptet, inte i csproj.

| Variant | Storlek | Krav på målmaskinen | Start till fönster |
|---|---|---|---|
| **Self-contained, komprimerad (vald)** | `MyLibrary.exe` ca 82 MB | Inget installerat .NET | ca 3,5 s |
| Framework-dependent (`--self-contained false`) | `MyLibrary.exe` ca 16 MB | .NET 10 Desktop Runtime x64 | ca 5 s |

- **Nativefiler som packas upp.** Allt ligger i exe-filen, men vid första start packas nativefilerna upp till `%TEMP%\.net\MyLibrary\<hash>\`, eller till `DOTNET_BUNDLE_EXTRACT_BASE_DIR` om den är satt. Därför krävs en skrivbar temp-mapp. Verifierat genom att starta `Release\MyLibrary.exe` mot en tom uppackningsmapp:
  - **Self-contained (vald):** `wpfgfx_cor3`, `PresentationNative_cor3`, `D3DCompiler_47_cor3`, `PenImc_cor3`, `vcruntime140_cor3`, `e_sqlite3` och `bass`.
  - **Framework-dependent:** bara `e_sqlite3` och `bass`. WPF-filerna kommer från den installerade `Microsoft.WindowsDesktop.App`.
- **Laddning.** WPF och SQLite laddas vid start. BASS laddas först vid uppspelning eller när vågformen ritas, och i båda varianterna laddades den från uppackningsmappen. Verklig ljuduppspelning testas inte automatiskt.
- **Språkresurser** (`sv`, `de` med flera) ligger i exe-filen.

## Begränsningar

- `Release\PowerShell\` (`MyLibrary.psd1`, `MyLibrary.psm1`) ligger som separata filer, eftersom `Import-Module` behöver dem. Modulen startar `MyLibrary.exe --search-api` i mappen ovanför och kräver inte `dotnet` i PATH.
- `Release\Handbok.html` är en kopia av den senast byggda `Doc\Handbok.html`. Bygg därför handboken före release, eller bygg om den efteråt så att handbokens skript uppdaterar kopian.
- `Release\QuickPlay\` är en publicerad kopia från `C:\Git\QuickPlay` och byggs inte här. Appen hittar spelaren i `QuickPlay\QuickPlay.WinUI.exe` bredvid exe-filen.
- Framework-dependent är ett alternativ om storleken spelar större roll än att slippa installera .NET. Byt då till `--self-contained false` och ta bort `EnableCompressionInSingleFile`.
