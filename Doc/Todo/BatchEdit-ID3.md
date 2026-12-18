# Batchredigering · P01

[Passplan](BatchEdit-pass.md) · [Fönster och regler](BatchEdit.md)

## Ingång och genvägar

[LibraryWorkspace.Commands](../../src/Shell/Workspace/LibraryWorkspace.Commands.cs) lägger i dag till Shortcut.Edit i menyn. [ListShortcut](../../src/Shell/Tracks/ListShortcut.cs) binder Edit till F2 och [LibraryListViewModel](../../src/Shell/Tracks/LibraryListViewModel.cs) anropar EditAt för aktuell cell. Behåll id, F2, långtryck och sparade genvägar. Byt menyplats i P07 och använd ett separat id för batch. Ctrl+Shift+E är ledigt i kontrollerade standardvärden och lokal settings.json. Test med sparad Copy på samma kombination visar att P07 måste respektera en befintlig bindning.

## Ramkarta

Text innebär Ersätt, Lägg till före, Lägg till efter och Rensa tagg. Tal innebär Ersätt och Rensa tagg. Skrivstöd nedan är mål för P04–P06. Etapp 1 läser och räknar enbart.

| Ram eller identitet | Visning och åtgärd | SQLite | Återställning |
|---|---|---|---|
| TPE1, TPE2, TCOM, TCON | Artist, Albumartist, Kompositör, Genre. Text med exakt ` / ` | artist, albumartist, composer, genre | Ordning, antal och ursprungliga värden. Bevara TCON-hanteringen för v2.3. |
| TIT2, TALB, TKEY | Titel, Album, Key. Text | title, album, musical_key | Tidigare text och förekomst |
| COMM | Kommentar. Text om entydig | comment | Språk, beskrivning och innehåll |
| TYER/TDRC, TBPM | År och BPM. Tal. Fullständiga datum skyddas | year, bpm | Hela ursprungsramen |
| TRCK, TPOS | Spårnummer, Disknummer och separata totalantal. Tal | track, disc, track_count, disc_count | Återställ respektive par tillsammans |
| TXXX med beskrivning EnergyLevel oavsett skiftläge | Energi, tal 1–10. En rad | energy | Ursprunglig stavning och värde |
| Övrig TXXX | Eget namn i separat namnrymd. Text när entydig | Ingen egen kolumn | Förekomst, beskrivning, kodning och textvärden |
| Övrig ram, inklusive APIC och PRIV | Ram-id, förekomst, text eller storlek. Skrivskyddad tills säker hantering verifierats | Ingen egen kolumn | Bevara orörd |
| ID3v1 utan användbar v2 | Standardvärden via TagLibSharp | Som för standardfält | Kontrollera originalformat och eventuell v2 som skapas vid första skrivning |

## Beslut och kontroll

- Räkna gemensamma värden från redigerbara filer. Filer som saknar ett eget fält bidrar med tomt värde. Filens ursprungliga ramförekomst måste kunna skiljas från tom text. Dubbla eller sammansatta ramar med osäker återställning skyddas. Teknisk identitet utgår från ram-id, beskrivning och förekomst. Omslagsdata dupliceras inte i minnet.
- För nummer och totalantal används separata fält. Bevara den andra delen vid ändring och prova rensning och ogiltiga kombinationer på disk i P04. Ett nummer över angivet totalantal ska inte skrivas.
- [CellEdit](../../src/Core/Data/CellEdit.cs) kräver Engine.Fields och en SQL-kolumn för varje ändrat fält. Återanvänd ReadCell och NormalizeTag. Utöka ReplaceTagFile i P04–P05 för totalantal och egna ramar. Filversion ska jämföras med inläsningen, även när bara egna fält ändras.
- [LibraryUndo](../../src/Core/Undo/LibraryUndo.cs) återspelar i dag ett fält i taget. [UndoHistory](../../src/Core/Undo/UndoHistory.cs) har textvärden före och efter. P06 behöver även ramidentitet och ursprunglig förekomst samt samordning per fil.
- [BatchTagChecks](../../src/Checks/BatchTagChecks.cs) använder temporära MP3- och AIF-kopior med ID3v2.3 och v2.4. TagLibSharp läste tillbaka TXXX, okänd XBAT, spår 2/12 och disk 2/3 i alla fyra fallen. Separat MP3 testas med ID3v1. Inga användarfiler ändras.
