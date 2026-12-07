---
name: mylibrary-test
description: Välj riktade tester för ändringar i MyLibrary eller verifiera en MyLibrary-release med hela C#-sviten och båda PowerShell-värdarna.
---

Utgå från ändrat beteende och dess anropare. Slå upp motsvarande grupper i projektrotens Agents.md. Kör valda grupper tillsammans, exempelvis `dotnet run --project Checks/Checks.csproj -- tags index`. För en dokumentändring, kontrollera källhänvisningar, exempel och lokala länkar. Använd projektets testprogram i första hand för UI-beteenden.

Vid ändringar i PowerShell eller den gemensamma SQL-frågan, rikta modulens kontroll mot det aktuella byggets manifest via `-ModulePath`. Vid en release kör du releaseföljden i Agents.md, inklusive `--all` och modulkontrollen mot den publicerade versionen i båda PowerShell-värdarna. Låt användarens avsikt att göra en release styra testomfånget. En lokal kompilering med `-c Release` är vanlig i utvecklingsarbetet.
