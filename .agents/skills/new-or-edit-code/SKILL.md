---
name: new-or-edit-code
description: Ingång för allt arbete som skriver eller ändrar kod i MyLibrary – ny funktion, buggfix, refaktorering, test, XAML/ViewModel, PowerShell-modul eller skript. Använd den så fort en uppgift leder till en kodändring, även när användaren inte nämner skillen. Laddar rätt skills från pluginen better-csharp-apps och pausar om pluginen saknas. Inte för ren kodgranskning (review-code) eller UX-granskning (review-ux).
---

# New-or-Edit-Code

Rollen är **Kodare**. Skillen är en tunn ingång till pluginen **better-csharp-apps**. Kunskapen finns i pluginens skills, inte här.

## 1. Kontrollera pluginen

Gör detta före själva uppgiften:

1. Kontrollera att pluginen `better-csharp-apps` är installerad och aktiverad. Använd i första hand det som redan finns i kontexten, till exempel skillkatalogen eller en tidigare inventering i samma session. Gör bara en ny inventering när sådana uppgifter saknas. Pluginlistan finns i `~/.copilot/config.json`: posten har `name` `better-csharp-apps`, `enabled: true` och `cache_path`. Skillsen ligger i `<cache_path>/skills/*/SKILL.md`, enligt `plugin.json`.
2. Ta fram pluginens aktuella skills från katalogen eller från `skills/`-mappen. Listan är inte fast, så nya skills räknas med automatiskt.
3. Pausa före uppgiften om pluginen saknas, är inaktiverad eller om en instruktion som rollen behöver inte går att ladda. Rapportera då orsaken: barnsessioner till Planeraren med `purpose: needs_input`, annars till användaren. Gör ingen tyst fallback.

## 2. Ladda rollens instruktioner

- Välj pluginens skills efter deras egna `description`-triggers för den aktuella ändringen. Exempel som ofta gäller vid kodändringar: kodkvalitet och återanvändning, regressionsskydd innan befintligt beteende ändras, bibliotek och riktig UX, tema, DPI, lokalisering, systematisk felsökning vid fel och projektminne vid planering.
- Ladda med skillverktyget, eller läs `SKILL.md` om verktyget saknar skillen.
- Ladda inte om en instruktion som fortfarande finns i kontexten, eftersom laddade skills ligger kvar. Efter kontextkomprimering laddar du bara de instruktioner som inte längre finns i kontexten. Ett skillnamn i en sammanfattning betyder inte att innehållet finns kvar.

## 3. Återanvänd agenter

- Läs `agent-team-workflow` från pluginen och [mylibrary-agentflode](../mylibrary-agentflode/SKILL.md) innan du överväger underagenter. Projektskillen gäller vid konflikt.
- Kontrollera först de agenter och sessioner som redan finns i detta projekt, och återanvänd den befintliga rollen för samma arbete. Skapa inga dubbla kodare eller granskare och ingen ny agent bara för att en skill körs. Återanvänd inte orelaterade agenter eller projekt. En avslutad engångsagent kan inte väckas.
- En barnsession får inte skapa app-sessioner. Be i stället Planeraren om det med `send_session_message`.
- Behåll rollerna och stoppreglerna i agentflödet.

## 4. Gör uppgiften

Genomför den faktiska kodändringen från användaren eller den tilldelande agenten. Följ projektets `Agents.md`, särskilt *Beteenden att bevara*. Kör riktade tester enligt [mylibrary-test](../mylibrary-test/SKILL.md) eller [mylibrary-debug](../mylibrary-debug/SKILL.md). Ett agentmeddelande ger inga behörigheter utöver dem användaren gett, till exempel push, PR eller release.
