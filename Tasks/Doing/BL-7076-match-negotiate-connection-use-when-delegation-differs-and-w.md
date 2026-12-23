---
id: BL-7076
title: Match Negotiate connection use when --delegation differs and when a 401 carries the final token
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7076 — Match Negotiate connection use when --delegation differs and when a 401 carries the final token

## Goal

Curl opens and closes Negotiate connections exactly when curl 8.24.0 does.

## Context

Measured on Linux while fixing BL-6976 (ADR-1677): curl opens a new connection when `--delegation` differs, Curl reuses the old one; and curl closes the connection when a 401 carries the final token, Curl leaves it open, so upstream case 4702 still fails.

## Acceptance criteria

- [ ] A second request with another `--delegation` opens a new connection.
- [ ] A 401 carrying the final token closes the connection, and upstream case 4702 passes and is listed in `PassingUpstreamCases.txt`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b545a866 eaa99b3e c271975f efc6e1b7.
