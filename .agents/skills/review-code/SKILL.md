---
name: review-code
description: Granska MyLibrary-kod, diff eller befintligt flöde för fel, dubbelarbete och testluckor utan att ändra kod.
---

# Granska kod

Kontrollera först att `better-csharp-apps` är aktiv. Återanvänd känd status. I Codex kan du bekräfta installation och aktivering med `codex plugin list` och hitta installerade skills i `~/.codex/plugins/cache/<marketplace>/better-csharp-apps/<version>/`. I GitHub Copilot kan du kontrollera `enabled` och `cache_path` i `~/.copilot/config.json`. Läs bara relevanta instruktioner i `skills/*/SKILL.md` utifrån deras beskrivningar. Pausa granskningen och ange orsaken om pluginen eller en nödvändig instruktion saknas.

Avgränsa till begärd ändring eller funktion. Läs dess väg i [kodkartan](../../../Doc/Kodkarta.md) och följ berörda anropare till närmaste test.

- Kontrollera om samma beteende redan finns. Påvisa konkret var en parallell väg skiljer sig eller riskerar att ge olika resultat.
- Använd berörda regler i [AGENTS.md](../../../AGENTS.md). Vid filskrivning, följ disk, SQLite och ångring. Vid skanning, följ commit och listans uppdatering.
- Belägg fynd med fil och rad, realistisk utlösare och följd. Prioritera dataförlust och felaktigt resultat. Skilj verifierade fel från saknad täckning. Utelämna hypotetiska ombyggnader och stilpreferenser.
- Rapportera viktigaste fynd först, testunderlag och vad som återstår. Ändra ingen kod.
