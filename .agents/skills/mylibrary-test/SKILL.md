---
name: mylibrary-test
description: Välj och kör relevanta Checks-grupper och modultester i MyLibrary vid verifiering, bygge eller release.
---

# Välj tester efter ändringen

Vid vanlig utveckling kör du bara grupper som täcker ändrat beteende och berörda anropare. Använd testprogrammet med temporära filer i första hand. För rena dokumentändringar räcker kontroll mot källkod, kommandon och länkar.

Kör från projektroten på Windows. En vanlig kompilering är `dotnet build src/MyLibrary.csproj`. Kontrollprogrammet visar gruppnamnen med `dotnet run --project src/Checks/Checks.csproj -- --list`. Exempel för ändringar som påverkar sökning och sparade vyer:

```powershell
dotnet run --project src/Checks/Checks.csproj -- search views
```

| Grupp | Välj vid ändringar i |
|---|---|
| `shell` | Skalöppning, långa sökvägar och filmarkering i Utforskaren |
| `media` | WAV, kvalitetsmarkering, samtidig skanning och flytt, modal förloppsdialog |
| `index` | Medieuppgifter, schema och omläsning av äldre index |
| `views` | Fältval och lagring av virtuella sökningar och dublettgrupper |
| `collections` | Egna biblioteksmappar, släppmål, fillänkar och mappflytt |
| `navigation` | Cache före delta, mappkön, förtur vid mappbyte, F5 och WPF-skalets mappträd |
| `pause` | Skannerns avbrott, sparad kö och återupptagning |
| `genres` | Genre Cleanup, förhandsvisning, sammanslagning och flerstegsångring |
| `tags` | ID3-läsning, cellskrivning och ångring av taggar inklusive delfel |
| `search` | Enkel och avancerad sökning, normalisering och mappfilter |
| `export` | M3U, CSV och platt kopiering från egna bibliotek och sparade sökningar samt Taggar och filnamn (mallar, Döp om filer från taggar, Läs taggar från filnamn) |
| `files` | Ångra och gör om filåtgärder, flytt, namnbyte, filkrockar och städning av index efter diskändringar |
| `duplicates` | Dublettgranskning, markeringssökning, papperskorg och överlappande rötter |
| `main` | Huvudfönster, cellredigering, skanningsuppdateringar, menyer, paneler och inställningar. `main` och `navigation` startar själva `WpfShellChecks` i egen process. |
| `djset` | DJ-matchning, intern spelare, spellistans ordning och export |

Vid ändringar i PowerShell-kontraktet eller delad SQL, kör även `src/Checks/SearchModule.ps1` mot de nybyggda modulfilerna. Skriptet kräver `python` i PATH. Ange `-ModulePath` för en lokal byggkopia.

För [debugbygge](../mylibrary-debug/SKILL.md) kan du förhandsgranska valet utan att bygga med `pwsh -NoProfile -File .agents/skills/mylibrary-debug/debug.ps1 -ListOnly`. Kontrollera valet mot beteendet ovan. Filnamnet avslöjar exempelvis inte om en ändring i Library.cs gäller gemensam SQL. Vid mallar och TagFileTargets, kontrollera särskilt att `export` ingår. Vid ändring i Core/Undo, välj `files` och `tags`. Kör bara saknade kontroller efter bygget.

För en [release](../mylibrary-release/SKILL.md) kör releaseskriptet hela sviten och modultester i Windows PowerShell 5.1 och PowerShell 7. Ett lokalt bygge med `-c Release` kräver i sig ingen publicering.
