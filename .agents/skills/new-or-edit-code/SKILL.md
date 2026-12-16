---
name: new-or-edit-code
description: Ändra kod, XAML, tester eller skript i MyLibrary. Använd vid implementation och felrättning.
---

# Ändra MyLibrary

Kontrollera först att `better-csharp-apps` är aktiv. Återanvänd känd status. I Codex kan du bekräfta installation och aktivering med `codex plugin list` och hitta installerade skills i `~/.codex/plugins/cache/<marketplace>/better-csharp-apps/<version>/`. I GitHub Copilot kan du kontrollera `enabled` och `cache_path` i `~/.copilot/config.json`. Läs bara relevanta instruktioner i `skills/*/SKILL.md` utifrån deras beskrivningar. Pausa kodändringen och ange orsaken om pluginen eller en nödvändig instruktion saknas.

- Utgå från [snabbvalet](../../../Doc/Kodkarta.md#snabbval-för-återanvändning). Leta efter ett befintligt kommando, en delad metod och ett test som redan gör hela eller delar av jobbet. Bekräfta skillnaden mot det önskade resultatet innan du skriver kod.
- Vid en bugg, reproducera med ett litet exempel. Utöka närmaste Checks-grupp när det behövs för att fånga felet. Återanvänd dess temporära filer.
- Vid en ny ingång, följ befintliga aktiveringsvillkor, urval, felhantering och ångring. Exempelvis ska en extra väg till filnamnsmallar gå via TagFileTargets. Behåll logiken i den gemensamma metoden.
- När en ändring påverkar flera ytor, följ de faktiska anroparna. Exempelvis kräver ändrad BuildQuery kontroll av både GUI och PowerShell. Ett rent etikettbyte behöver ingen SQL-genomgång.
- Kör [riktade kontroller](../mylibrary-test/SKILL.md). Uppdatera bara berörda hänvisningar enligt [AGENTS.md](../../../AGENTS.md).
