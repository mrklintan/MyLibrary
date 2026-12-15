---
name: mylibrary-test
description: Välj riktade tester för ändringar i MyLibrary eller verifiera en MyLibrary-release med hela C#-sviten och båda PowerShell-värdarna.
---

Utgå från ändrat beteende och dess anropare. Slå upp motsvarande grupper i projektrotens Agents.md, eller låt [debugskillen](../mylibrary-debug/SKILL.md) välja dem från ändrade filer och bygga till `debug\`. Kör valda grupper tillsammans, exempelvis `dotnet run --project src/Checks/Checks.csproj -- tags index`. För en dokumentändring, kontrollera källhänvisningar, exempel och lokala länkar. Använd projektets testprogram i första hand för UI-beteenden.

Vid ändringar i PowerShell eller den gemensamma SQL-frågan, rikta modulens kontroll mot det aktuella byggets manifest via `-ModulePath`. Vid en release följer du [releaseskillen](../mylibrary-release/SKILL.md), som kör `--all` och modulkontrollen mot den publicerade versionen i båda PowerShell-värdarna. Låt användarens avsikt att göra en release styra testomfånget. En lokal kompilering med `-c Release` är vanlig i utvecklingsarbetet.
