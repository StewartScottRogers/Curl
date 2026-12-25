---
id: BL-7148
title: Fix the dotnet format final-newline and charset errors in the Core, Networking and Http unit test files
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests/AltSvcCurl8240Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt167Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd407Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd408Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/TestCertificateNames.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7148 — Fix the dotnet format final-newline and charset errors in the Core, Networking and Http unit test files

## Goal

`dotnet format --verify-no-changes` reports nothing for the Core, Networking and Http unit test projects.

## Context

Seen on 2026-12-23 while verifying BL-7135 and BL-7044: FINALNEWLINE errors in several test files, a CHARSET error in
FitnessStd337Tests.cs, and in Curl.Core also whitespace errors under AltSvc. Run the command for the current list.

## Acceptance criteria

- [x] `dotnet format <project> --verify-no-changes` is clean for the three unit test projects, with no behaviour change.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 437dad0a.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
