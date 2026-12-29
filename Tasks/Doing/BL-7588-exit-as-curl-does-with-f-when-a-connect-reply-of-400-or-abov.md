---
id: BL-7588
title: Exit as curl does with -f when a CONNECT reply of 400 or above is broken or cut short
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary]
requirement: none
created: 2026-12-28
completed:
---
# BL-7588 — Exit as curl does with -f when a CONNECT reply of 400 or above is broken or cut short

## Goal

With `-f`, Curl exits with curl's code when a proxy answers CONNECT with a status of 400 or above but the reply itself is broken or cut short.

## Context

Measured in BL-7581 against curl 8.24.0 on Windows and Linux: curl exits with the reply's own code (8, 43 or 56), Curl with 22. Seen over http, https, ftp and ws, for a 403 that is cut short or holds a NUL, a stray carriage return or a line without a colon, and for a 407 followed by a refused or cut reply. Each protocol handler makes the test itself (`ProxyConnectResponseCode >= 400`), so the fix belongs in one shared place.

## Acceptance criteria

- [ ] Every reply named in Context, with `-f`, gives curl 8.24.0's exit code and error text; measured on Windows and Linux.
- [ ] A whole CONNECT reply of 400 or above still gives exit 22 with `-f` where curl gives it.
- [ ] No protocol handler decides this by itself any more, or Notes say why one must.
- [ ] Unit tests in the changed libraries pin it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 97a2819e 24b382cd 04c3567b 99424f2c c271975f efc6e1b7.
