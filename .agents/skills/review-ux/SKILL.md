---
name: review-ux
description: Granska ett användarflöde i MyLibrary, inklusive tangentbord, fokus, tema och DPI. Använd för UX-bedömning utan kodändringar.
---

# Granska ett användarflöde

Kontrollera först att `better-csharp-apps` är aktiv. Återanvänd känd status. I Codex kan du bekräfta installation och aktivering med `codex plugin list` och hitta installerade skills i `~/.codex/plugins/cache/<marketplace>/better-csharp-apps/<version>/`. I GitHub Copilot kan du kontrollera `enabled` och `cache_path` i `~/.copilot/config.json`. Läs bara relevanta instruktioner i `skills/*/SKILL.md` utifrån deras beskrivningar. Pausa granskningen och ange orsaken om pluginen eller en nödvändig instruktion saknas.

Följ det efterfrågade flödet från startläge till synligt resultat. Jämför med rätt avsnitt i [handboken](../../../Doc/Anvandarhandbok.md). Kontrollera relevanta övergångar, exempelvis Tab i cellredigering jämfört med tangenttryck i listan.

Börja med [Checks](../mylibrary-test/SKILL.md). Välj tema och DPI efter berörd vy. Vid kvarvarande visuell fråga, använd en temporär datamapp med `--data-directory`. Rikta UI Automation till MyLibrary-processen, fånga bara appens fönster och skicka aldrig globala tangenttryck.

Rapportera observation, steg, användarkonsekvens och berörd vy. Ange vad som endast bedömts i källan. Ändra ingen kod.
