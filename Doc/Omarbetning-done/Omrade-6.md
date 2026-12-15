# Område 6 – Dubbletter och Genre Cleanup

Status: Klart efter 3 iterationer; båda granskarna godkände iteration 3. Lokal release: `Release\omrade-6\`. Gemensamma klart-kriterier finns i [README](README.md). Bygger på område 3–5.

## Mål
Dublettgranskning och Genre Cleanup blir WPF-vyer med samma resultat och samma ångermöjligheter som i dag.

## Omfattning
- **Dublettgranskning** (`UI/Desk.DuplicateGroup.cs`, `UI/DuplicateMarks.cs` och `Core/Search/DuplicateQuality.cs`):
  - Grupper, kvalitetsjämförelse, markering och flytt till papperskorgen via tjänsten från område 4.
  - Överlappande rötter.
  - Sparade dublettgrupper hanteras via område 5.
  - WPF-dialog eller dokumentflik utan fasta pixelmått (Område 2 Kod K3).
- **Genre Cleanup** (`UI/Desk.GenreCleanup.cs` och `Core/Data/GenreCleanup.cs`):
  - Förhandsvisning, sammanslagning och flerstegsångring.
  - Stegvis guide enligt Fluent-mönster (Område 2 Kod K3).
- **Flakigt prov: Genre Cleanup steg 3.** Felsök enligt systematic-dotnet-debugging: reproducera, ställ en hypotes och skriv ett test. Proven ska vara stabila och skrivas om mot WPF-vägen. Felet får inte döljas med fördröjningar.

## Bevara
- Ångringen i flera steg.
- Markeringssökningen från område 5 ska fortsätta fungera mot dublettmarkeringar.

## Tester
- Checks-grupperna `duplicates`, `genres`, `tags` och `files`.
- Kör `genres` minst 5 gånger i följd utan fel för att visa att det flakiga provet är löst.

## Genomfört (iteration 1)
- `Shell/Dialogs/DuplicateReviewWindow.cs` ersätter WinForms-granskningen. Den återanvänder `LibraryList`, `DuplicateMarks`, `MarkSearchDialog`, `RecycleProgress` och `MenuEntry`. Fönstrets läge och kolumnbredder sparas i `settings.json`. `DuplicateColumns` behåller fysiska pixlar för kompatibilitet med äldre inställningar och räknas om till DIP vid läsning.
- `Shell/Dialogs/GenreCleanupWindow.cs` ersätter WinForms-verktyget med samma förhandsvisning, sammanslagning och flerstegsångring i `Library`.
- Flakigt prov, orsak: det gamla provet postade `Keys.Down` till listan och körde bara en `DoEvents` innan det kontrollerade resultatet. Meddelandet hann ibland inte bearbetas. De nya proven i `Checks/WpfToolChecks.cs` skickar synkrona routade tangenthändelser och väntar på verktygets egna `Task`, utan fördröjningar. `genres` och `duplicates` har körts 5 gånger i följd utan fel.

## Risker
- Massändringar av taggar. Testa bara mot temporära kopior och aldrig mot användarens data.
