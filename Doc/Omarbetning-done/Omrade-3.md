# Område 3 – Biblioteksvy och sökning

Status: Klart efter 2 iterationer; båda granskarna godkände iteration 2. Gemensamma klart-kriterier finns i [README](README.md).

Användarens beslut (alternativ B): listan blir WPF-DataGrid först i område 4, tillsammans med cellediteringen, så att appen alltid har exakt en lista.

## Mål
Sökrutan, Avancerad sökning, statusraden, mappfiltret, den delade frågebyggnaden och bakgrundsskanningen flyttas från WinForms-Desk till WPF och tjänster i skalet. Listan ligger kvar i den hostade Desk tills område 4.

## Omfattning
- **Delad frågebyggnad.** Mappnycklar och frågor byggs i `Core/Data/LibraryScope.cs`, som både skalet och Desk använder.
- **Mappträdet.** Valet i `FolderPane` styr listans mappfilter. Cache före delta, mappkö, förtur vid mappbyte och F5 enligt gruppen `navigation`.
- **Enkel sökning.** Sökrutan i skalet använder `Core/Search/Engine.cs` med samma parametriserade SQL som `--search-api`.
- **Avancerad sökning.** Regelbyggaren i ribbonen/panel ska använda `RuleInput` från område 2. Den ska ha samma regelordning, normalisering och visningsnamn som sökmotorn.
- **Bakgrundsskanning** (`UI/Desk.BackgroundScan.cs` → tjänst och ViewModel):
  - Radändringar publiceras efter commit.
  - Den bundna samlingen återanvänds.
  - En oförändrad skanning lämnar rader, markering och pågående redigering ifred.
  - Manuell skanning fungerar med avstängd bakgrundsskanning.
  - Paus, sparad kö och återupptagning (gruppen `pause`).
- **Statusrad.** Antal och skanningsförlopp, med förlopp enligt Fluent-mönster.

## Utanför omfattningen
Listvyn, celleditering, filoperationer och visning i Utforskaren från listan (område 4), egna bibliotek och sparade sökningar (5), dubbletter (6) och DJ-set (7). De kan fortsatt användas via den hostade Desk tills deras område är klart.

## Bevara
- `--search-api` och PowerShell-modulens `ValidateSet` ska vara oförändrade.
- Visningsvärden hålls åtskilda från normaliserad söktext.
- WAV visas med filnamnsstammen som titel.
- Fönster- och kolumnlayout i `settings.json` ska fortsätta fungera.

## Tester
- Checks-grupperna `search`, `navigation`, `pause`, `index`, `main` och `views`.
- `SearchModule.ps1` i PowerShell 5.1 och 7, eftersom den delade SQL:en berörs.
- WPF-kontroller i `WpfShellChecks`/`WpfDpiChecks` för sökraden och statusraden vid 100, 150 och 200 %.

## Risker
- Bakgrundsuppdateringen får inte nollställa markering eller rullning i den hostade listan.
- Sökrutan i skalet och listan i Desk måste dela samma tillstånd (`settings.json`: `Text`, `Recursive`, `Rules`, `Folder`).

## Känd instabilitet
- `main`: cellredigeringsstegen i den hostade WinForms-listan (långklick, F2, Tab och Escape i `Checks/Program.cs`) skickar fönstermeddelanden till listans och redigerarens handtag och väntar sedan på redigeraren. De har fallerat tillfälligt när datorn användes samtidigt under körningen. Inga globala tangenttryck används, och kontrollen hoppas inte över. Stegen skrivs om mot WPF-listan i [område 4](Omrade-4.md). Vid ett tillfälligt fel körs `main` om utan andra aktiva fönster.
