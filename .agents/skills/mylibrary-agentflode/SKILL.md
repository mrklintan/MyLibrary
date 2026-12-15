---
name: mylibrary-agentflode
description: Arbetsflöde för omskrivningen av MyLibrary med fyra roller – Planerare, Kodare, Kodgranskare och UX-granskare. Använd när du arbetar som någon av rollerna, skickar jobb mellan agenter, avgör om en iteration är klar eller när arbetet ska pausas.
---

# Agentflöde för MyLibrary

**Planeraren äger planen och användarkontakten. Kodaren äger koden. Granskarna äger sina fynd.** Agenterna skickar jobb direkt till varandra och pausar och skickar en iterationsstatus till Planeraren efter varje granskningsrunda, och kontaktar Planeraren dessutom vid klart område, paus eller beslut som kräver användaren.

Områden, låsta beslut och status finns i [omskrivningsplanen](../../../Doc/Omarbetning-done/Omskrivningsplan.md). Kodaren uppdaterar statuskolumnen vid varje KLART-rapport. Läs [områdesuppgifterna](../../../Doc/Omarbetning-done/README.md) inför varje område. Vid KLART uppdaterar Kodaren områdesfilens Status-rad samt historiken och de överförda fynden i README.

## Roller

| Roll | Ansvar | Får inte |
|---|---|---|
| **Planerare** (Projektets chatt) | Delar upp arbetet i hela områden med klart-kriterier. Startar ett område i taget. Gör den samlade avstämningen med användaren. Fattar beslut vid paus. | Skriva kod. |
| **Kodare** | Implementerar ett helt område: XAML-vy, ViewModel, logik, tester och dokumentation (kodkarta, handbok). Kör riktade `Checks`-grupper. Skickar iterationer till båda granskarna. Åtgärdar fynd. | Pusha, skapa PR eller ändra omfång utan Planeraren. |
| **Kodgranskare** | Granskar arkitektur, korrekthet, återanvändning och tester. | Ändra kod. Granska annat än en inskickad iteration. |
| **UX-granskare** | Granskar gränssnitt, flöden, tillgänglighet och mörkt tema. Får bygga och starta appen från Kodarens checkout för skärmbilder. | Ändra kod. Granska annat än en inskickad iteration. |

## Gemensamma regler

- Utgå från arbetskopian med DJ-set och spelare, inklusive ocommittade och ospårade filer. **Pusha aldrig, skapa aldrig PR och ladda aldrig upp kod.** Lokala commits är tillåtna.
- Följ `Agents.md`, särskilt **Beteenden att bevara**. Användardata (`library.sqlite`, `settings.json`), sök-API:t och PowerShell-modulen ändras inte.
- Testramverket är `Checks` (`dotnet run --project src/Checks/Checks.csproj -- <grupper>`). Lägg inte till något annat testramverk. Kodaren bygger och väljer riktade grupper med [mylibrary-debug](../mylibrary-debug/SKILL.md) och levererar releaser med [mylibrary-release](../mylibrary-release/SKILL.md).
- Varje roll använder sin ingångsskill: Kodaren [New-or-Edit-Code](../new-or-edit-code/SKILL.md), Kodgranskaren [Review-Code](../review-code/SKILL.md) och UX-granskaren [Review-UX](../review-ux/SKILL.md). Ingångsskillen laddar rollens relevanta skills från pluginen `better-csharp-apps` och pausar om pluginen saknas. `agent-team-workflow` motsvarar detta flöde; vid konflikt gäller denna skill. Nya paket redovisas med namn, licens och skäl i iterationsmeddelandet.
- Ingen micro review. Granskning sker bara på en hel iteration.
- **Skicka aldrig globala tangenttryck och ta aldrig skärmdumpar av hela skärmen.** Styr appen med UI Automation mot MyLibrary-processen, eller med meddelanden till dess egna fönster. Fånga bara appens eget fönster, till exempel med RenderTargetBitmap eller PrintWindow. Starta appen bara med `--data-directory` till en temporär mapp.

## Flöde för ett område

1. **Planeraren** skickar området till Kodaren: omfång, klart-kriterier och berörda `Checks`-grupper.
2. **Kodaren** implementerar hela området, bygger och kör grupperna. Skickar sedan samma iterationsmeddelande till båda granskarna.
3. **Granskarna** granskar parallellt och svarar direkt till Kodaren med fynd.
4. **Mellan iterationer:** När båda granskarnas fynd har kommit pausar alla tre agenterna. Kodaren skickar en iterationsstatus till Planeraren (`purpose: handoff`). Planeraren svarar *Fortsätt*, *Ändrad riktning* eller *Paus*. Ingen agent startar nästa iteration innan svaret kommit.
5. **Kodaren** åtgärdar fynden och skickar nästa iteration. Upprepa från steg 3.
6. **Klart** när båda granskarna svarar *Godkänt* och testerna är gröna. Kodaren skickar då en klarrapport till Planeraren.
7. **Planeraren** gör den samlade avstämningen med användaren och startar nästa område.

## Meddelanden

Använd `send_session_message` med mottagarens sessions-id från kickoff. Skicka bara meddelanden som ändrar mottagarens arbete. Om ett direktmeddelande inte går fram, skicka det till Planeraren som vidarebefordrar.

**Iteration (Kodare → granskare)**
```
Område <n>, iteration <i>
Ändrat: <filer/moduler i korthet>
Tester: <grupper och resultat>
Nya paket: <namn, licens, skäl eller "inga">
Åtgärdade fynd: <id:n>
```

**Fynd (granskare → Kodare)**
```
Område <n>, iteration <i>: Godkänt | Ändringar krävs
B1 [Blockerande] <fil:rad> – <problem> – <förväntat>
F1 [Bör] ...
K1 [Kan] ...
```
Endast *Blockerande* hindrar godkännande. Behåll samma id för ett fynd mellan iterationer.

**Iterationsstatus (Kodare → Planerare, `purpose: handoff`)**
```
STATUS område <n> efter iteration <i>
Pågår: <vad som gjorts och vad som är nästa steg>
Blockerande fynd per iteration: <t.ex. 4 → 3>
Förbättring: Ja | Nej
Väntar på: Planerarens Fortsätt / beslut
```

## Paus när förbättringen uteblir

Efter varje granskningsrunda jämför Kodaren antalet öppna blockerande fynd mot föregående iteration. **Pausa** när något av följande gäller:

- Antalet öppna blockerande fynd minskar inte mellan två iterationer i följd.
- Samma blockerande fynd återkommer efter att ha markerats som åtgärdat.
- Kodaren och en granskare är oense om ett fynd efter två svar.
- Området har nått 5 iterationer utan godkännande.
- Ett beslut kräver användaren (omfång, beteendeändring, nytt paket med licensfråga).

När förbättringen uteblir markeras `Förbättring: Nej` i iterationsstatusen och Kodaren skickar i stället pausrapporten med `purpose: needs_input`. Planeraren lyfter beslutet till användaren.

Vid paus:
1. Kodaren meddelar båda granskarna **Paus** och alla slutar arbeta på området.
2. Kodaren skickar en pausrapport till Planeraren med `purpose: needs_input`:
```
PAUS område <n> efter iteration <i>
Orsak: <regel ovan>
Blockerande fynd per iteration: <t.ex. 4 → 3 → 3>
Öppna fynd: <id, granskare, kort beskrivning, Kodarens ståndpunkt>
Förslag: <alternativ att välja mellan>
```
3. Ingen agent fortsätter förrän Planeraren svarar med ett beslut.

## Klarrapport (Kodare → Planerare, `purpose: handoff`)
```
KLART område <n> efter <i> iterationer
Levererat: <funktioner i korthet>
Tester: <grupper, resultat>
Kvarstående Bör/Kan-fynd: <lista eller "inga">
Att granska manuellt: <UX-punkter för användaren>
```
