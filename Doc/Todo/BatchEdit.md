# Batchredigerare för taggar i MyLibrary

[Implementeringsplan och passlogg](BatchEdit-pass.md) · [Kodkarta](../Kodkarta.md)

## Mål och ingångar

Markera en eller flera filer i Musikbibliotek. Öppna **Redigera…**, kryssa i exempelvis Genre, skriv House och välj **Skriv taggar**. Alla markerade, redigerbara filer får det valda värdet. Övriga taggar bevaras. En körning med ändringar är ett gemensamt ångersteg.

| Ingång | Beteende |
|---|---|
| Högerklick → Redigera… | Ersätter det gamla menyvalet Redigera på samma plats mellan Kopiera och Visa i Explorer. Öppnar ett nytt fönster. |
| Ctrl+Shift+E | Öppnar samma fönster från listan. |
| Bibliotek → Taggar och filnamn → Redigera… | Använder samma kommando och urval. |
| F2 eller långtryck | Fortsätter redigera aktuell cell. Befintliga genvägar, Tab och textredigering bevaras. |

Ingen markering innebär inaktivt kommando. Lås urvalet till sökvägarna vid öppning. Samma fil ska behandlas en gång även om flera länkar pekar på den.

## Fönstret

En sammanhängande, alfabetiskt sorterad lista enligt aktuellt gränssnittsspråk. Standardtaggar och egna taggar visas tillsammans. Ingen gruppering, separat förhandsgranskning, klickbar resultatvy eller filtrering av filer efter status.

```text
 Redigera taggar                                          ─  □  ×
 ────────────────────────────────────────────────────────────────
 [ Sök tagg…                                                   ]

   Tagg ▲          Åtgärd                 Värde
 ☐ Album           [Ersätt           ▾]   [Summer 2026         ]
 ☐ Artist          [Ersätt           ▾]   [<olika värden>      ]
 ☐ BPM             [Ersätt           ▾]   [<olika värden>      ]
 ☐ Disknummer      [Ersätt           ▾]   [1                   ]
 ☑ Genre           [Ersätt           ▾]   [House               ]
 ☐ Kommentar       [Ersätt           ▾]   [                    ]
 ☐ Spårnummer      [Ersätt           ▾]   [<olika värden>      ]
 ☐ Titel           [Ersätt           ▾]   [<olika värden>      ]
 ☐ År              [Ersätt           ▾]   [2026                ]

 [+ Lägg till tagg]
 ────────────────────────────────────────────────────────────────
 1 vald tagg · 98 ändras · 28 oförändrade · 2 hoppas över
 [Återställ]                           [Skriv taggar] [Avbryt]
```

Skissen visar ett urval av taggarna. Bara listan rullar. Sökning, Lägg till tagg, statusrad och knappar är åtkomliga även i ett litet fönster. Fönstret kan storleksändras, maximeras och återställas. Spara storlek och maximering enligt appens befintliga mönster.

### Rader och sökning

- Varje redigerbar rad har kryssruta, taggnamn, åtgärdslista och textfält. Alla rader börjar avmarkerade med inaktiva kontroller för åtgärd och värde.
- Visa gemensamt värde som vanlig text. Om alla saknar värde visas ett tomt fält. Vid olika värden, även en blandning av tomt och ifyllt, visas den lokaliserade platshållaren kursivt i en tydlig temaanpassad färg. Den är aldrig inmatad text och får aldrig skrivas till fil.
- Kryssa i en rad för att aktivera den. Ersätt är förvalt. Fokusera textfältet och markera gemensamt värde. Platshållaren försvinner vid inmatning. Avmarkering tar bort radens planerade ändring.
- Sök tagg… filtrerar taggnamn direkt. Dolda val fortsätter gälla och räknas i statusraden. Visa antalet dolda val när ett sökfilter döljer ikryssade rader. Återställ gäller även dessa.
- Tangentbordet ska räcka för hela flödet. Ctrl+F fokuserar sökningen. Tab går mellan aktiva kontroller. Mellanslag växlar en fokuserad kryssruta och skriver mellanslag i textfält. Ctrl+Enter använder samma validering som Skriv taggar. Esc avbryter före skrivning.

### Endast fyra åtgärder

| Åtgärd | Textfält | Effekt per fil med befintligt värde `Live` |
|---|---|---|
| Ersätt | Aktivt | `House` ger `House`. Tom inmatning lämnar värdet orört. |
| Lägg till före | Aktivt, börjar tomt | `DJ - ` ger `DJ - Live`. |
| Lägg till efter | Aktivt, börjar tomt | ` Mix` ger `Live Mix`. |
| Rensa tagg | **Tomt och inaktivt** | Ta bort innehållet. Kryssrutan och åtgärdslistan förblir aktiva. |

Före och efter använder varje fils eget värde och bevarar inmatade mellanslag exakt. Ingen automatisk avgränsare. En tom inmatning ger ingen ändring. Ett byte till Rensa tagg får aldrig lämna tidigare inmatning aktiv i bakgrunden. En redan tom tagg behöver inte rensas.

Numeriska fält, inklusive år, BPM, energi, spårnummer, disknummer och totalantal, tillåter enbart Ersätt och Rensa tagg. Validera enligt respektive fält. Visa fel på rätt rad, även om den behöver göras synlig. Blockera skrivning vid ogiltig inmatning.

### Flera värden i samma tagg

I flervärdesfält som Genre, Artist, Albumartist och Kompositör skiljer exakt ` / ` värdena åt. `House / Funk` är två värden i en fil. Om alla markerade filer har dessa värden i samma ordning visas `House / Funk`. Platshållaren `<olika värden>` används när filerna skiljer sig åt.

| Befintlig genre | Åtgärd | Inmatning | Resultat i filen |
|---|---|---|---|
| `House / Funk` | Ersätt | `Disco / Funk` | `Disco / Funk` |
| `Disco / Funk` | Lägg till före | ` / House` | `House / Disco / Funk` |
| `Disco / Funk` | Lägg till före | `House / ` | `House / Disco / Funk` |
| `Disco / Funk` | Lägg till efter | ` / House` | `Disco / Funk / House` |
| Tomt | Lägg till före | ` / House` | `House` |

Vid Lägg till före godtas även en inledande avgränsare som i exemplet. Placera den mellan tillägget och de befintliga värdena. Utelämna avgränsaren om det befintliga fältet är tomt. Bevara ordningen och gör tillägget en gång per fil. Utan uttrycklig avgränsare gäller vanlig textbearbetning. Ett snedstreck utan omgivande mellanslag, som i `AC/DC`, hör till värdet.

## Vilka taggar visas?

Läs taggar från själva filerna i bakgrunden. Ta med alla standardfält och unionen av taggar som förekommer i minst en vald fil. Läs MP3 och AIF med ID3v2 och ID3v1 som reserv enligt projektets befintliga beteende. WAV saknar redigerbara taggar.

- **Standardfält** omfattar bland annat Artist, Titel, Album, Albumartist, År, Genre, Kommentar, Kompositör, BPM, Key, Energi, Spårnummer, Disknummer och deras totalantal.
- **Övriga ID3-fält** inventeras efter verklig ramtyp. Visa läsbara värden och låt användaren ändra säkert stödda textfält. Bevara språk, beskrivningar, ordning och flervärden. Binära, privata och otolkade ramar visas skrivskyddat med typ och storlek där det går. Ingen redigering av omslag eller programspecifik analysdata.
- **Egna taggar** omfattar användardefinierade textfält, TXXX. Visa deras egna namn. Identifiera dem med ramtyp och beskrivning så att exempelvis TXXX:Artist hålls skild från Artist. EnergyLevel visas bara som Energi när den hanteras av befintlig kod. Bevara okända och dubbla ramar utan att slå ihop dem av misstag.
- **+ Lägg till tagg** frågar efter namn och värde för en egen texttagg. Kontrollera tomt namn och namnkonflikter. Visa den nya raden ikryssad i listan. Skapa taggen på disk först vid Skriv taggar. Rensa en egen tagg genom att ta bort just den valda ramen. Filer där den redan saknas lämnas orörda.

## Status och skrivning

Statusraden räknar valda taggar och unika filer. Varje fil räknas en gång som ändrad, oförändrad eller överhoppad. Summan ska motsvara urvalet. Exemplet i skissen omfattar 128 filer. Uppdatera beräkningen när en rad ändras utan att läsa om musikfilerna för varje tangenttryckning.

- Visa inläsningsförlopp och tillåt avbrott. Skrivning kräver färdig inläsning och giltiga val. Om inga värden ändras ska inga filer skrivas och inget ångersteg skapas.
- **Återställ** tar bort samtliga pågående ändringar och osparade egna taggar. **Avbryt** stänger utan att ändra filerna.
- **Skriv taggar** använder samma beräkning som statusraden. Kontrollera filversion och berörda värden före skrivning. Hoppa över ändrade, låsta, saknade, oläsbara eller skrivskyddade filer. Rapportera orsaker via befintlig felhantering och fortsätt med nästa fil.
- Skriv alla valda ändringar i en fil tillsammans. Samordna fil, SQLite och historik med befintlig återställning vid fel. Publicera ändrade rader efter commit. Bevara markering och listans sortering.
- **Ctrl+Z och Ctrl+Y** omfattar alla lyckade ändringar i ett gemensamt steg, även skapade eller borttagna egna taggar. Historiken ska fungera efter omstart och skydda filer som ändrats externt.

## Språk

| Funktion | English | Svenska | Español |
|---|---|---|---|
| Meny | Edit… | Redigera… | Editar… |
| Fönster | Edit tags | Redigera taggar | Editar etiquetas |
| Olika värden | `<multiple values>` | `<olika värden>` | `<varios valores>` |
| Åtgärder | Replace, Prepend, Append, Clear tag | Ersätt, Lägg till före, Lägg till efter, Rensa tagg | Reemplazar, Añadir al principio, Añadir al final, Borrar etiqueta |

Engelska är standard. Översätt även validering, statusrad, fel och hjälptexter. Användarens taggnamn och värden förblir oförändrade.

## Avgränsning och tekniska utgångspunkter

De fyra åtgärderna ovan är hela åtgärdslistan. Automatisk numrering, regelbaserad textbearbetning, regex, kopiering mellan fält och sparade batchmallar ingår inte i detta projekt.

Följande är föreslagna standardval för detaljer som inte fastställts i skissen. Dokumentera utfallet i P01.

- Beräkna gemensamma värden från läsbara, redigerbara filer. Filer som måste hoppas över räknas separat.
- Ändra nummer och totalantal oberoende där filformatet tillåter. Om en kombination inte kan sparas utan förlust ska det framgå före skrivning.
- Visa osäkra ramvarianter som skrivskyddade med förklaring tills de kan läsas, skrivas och ångras förlustfritt.
