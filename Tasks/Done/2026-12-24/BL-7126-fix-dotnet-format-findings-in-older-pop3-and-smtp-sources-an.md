---
id: BL-7126
title: Fix dotnet format findings in older Pop3 and Smtp sources and tests
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Pop3, Original/Protocols/Smtp]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7126 — Fix dotnet format findings in older Pop3 and Smtp sources and tests

## Goal

`dotnet format --verify-no-changes` is clean for the Pop3 and Smtp libraries and their test projects.

## Context

Measured on 2026-12-22 by the lane on BL-7020: FINALNEWLINE findings in `Pop3ReplyMissingException.cs`, `SmtpReplyMissingException.cs`, `Bl6473ResponseReadingErrnoTests.cs`, and `FitnessStd414Tests.cs` and `FitnessStd415Tests.cs` of both test projects, and a WHITESPACE finding in `Pop3CommandLineText.cs` (line 31). The output was cut to its last lines, so run it again for the full list.

## Acceptance criteria

- [x] `dotnet format <project> --verify-no-changes` exits 0 for all four projects, and their fast tests pass.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5bd53b7d.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
