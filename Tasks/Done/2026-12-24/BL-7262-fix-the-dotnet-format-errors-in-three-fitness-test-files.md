---
id: BL-7262
title: Fix the dotnet format errors in three fitness test files
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitTests/FitnessExt164Tests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd387Tests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd417Tests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7262 — Fix the dotnet format errors in three fitness test files

## Goal

`dotnet format --verify-no-changes` is clean for the three test files.

## Context

Measured by lane 6 on 2026-12-23: `dotnet format --verify-no-changes` reports `IMPORTS` in `FitnessExt164Tests.cs(1,1)`, and `WHITESPACE` in `FitnessStd387Tests.cs(58,6)` and `FitnessStd417Tests.cs(43,21)`. Other files of those projects were not looked at beyond that run.

## Acceptance criteria

- [x] `dotnet format <project> --verify-no-changes` reports none of the three files for the OciRegistry and Console unit test projects, and their tests still pass.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 77298bc8.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
