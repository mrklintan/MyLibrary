---
name: mylibrary-agentflode
description: Samordna flera agenter i MyLibrary när användaren uttryckligen ber om arbetsdelning mellan agenter.
---

# Arbetsdelning

För vanligt arbete räcker en agent och [projektinstruktionerna](../../../AGENTS.md). Flera berörda filer eller en granskning kräver i sig ingen extra agent.

- Avgränsa varje uppdrag till ett resultat, berörda filer och relevanta kontroller. Skicka sökvägar och symboler. Återanvänd pågående arbete.
- Låt bara en person eller agent ändra en given fil åt gången. Dela upp oberoende delar om det sparar arbete. Granskare rapporterar konkreta fynd med fil, rad och konsekvens.
- Samordnaren hanterar gemensamma kontrakt, sammanställer diffen och kör återstående kontroller en gång. Öppna endast berörda delar igen vid nya fynd.
- Vid en verklig målkonflikt, sammanfatta beslutet som behövs. Avsluta när användarens mål är verifierat och redovisa eventuella luckor.

Den avslutade [WPF-omskrivningen](../../../Doc/Omarbetning-done/README.md) är historik. Dess roller, rapportmallar och granskningsrundor gäller bara det tidigare projektet.
