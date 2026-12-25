---
id: BL-7265
title: Add the missing final newline to AltSvcCurl8240Tests.cs
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests/AltSvc/AltSvcCurl8240Tests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7265 — Add the missing final newline to AltSvcCurl8240Tests.cs

## Goal

`dotnet format Transfer/Core/Curl.Core.UnitTests --verify-no-changes` is clean for that file.

<!-- One sentence: the observable outcome once this task is done. -->

## Context

Measured on 2026-12-23: the command reported `FINALNEWLINE` at line 115 of that file.

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [x] The command above reports nothing for the file.


## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR. The unfilled template line under Acceptance criteria was left as it was.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 26075d80 fbecace0.
- 2026-12-24: Doing -> Backlog. an unfilled template line was removed from its criteria; claiming it again with the criteria as they stand
- 2026-12-24: Backlog -> Doing. Criteria at claim: 26075d80.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
