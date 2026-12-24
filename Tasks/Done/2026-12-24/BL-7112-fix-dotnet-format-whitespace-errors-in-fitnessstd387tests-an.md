---
id: BL-7112
title: Fix dotnet format whitespace errors in FitnessStd387Tests and FitnessStd417Tests
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/FitnessStd387Tests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd417Tests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7112 — Fix dotnet format whitespace errors in FitnessStd387Tests and FitnessStd417Tests

## Goal

`dotnet format Hosts/Curl/Curl.Console.UnitTests --verify-no-changes` is clean.

## Context

Measured 2026-12-22 (BL-7004): it reports WHITESPACE errors at `FitnessStd387Tests.cs(58,6)` and `FitnessStd417Tests.cs(43,21)`, exit 2.

## Acceptance criteria

- [x] `dotnet format Hosts/Curl/Curl.Console.UnitTests --verify-no-changes` exits 0.

## Notes

- 2026-12-24 (session lane 7): done by one `dotnet format` pass over BL-7093, 7112, 7116, 7124, 7126, 7148, 7262 and 7265, in the one commit that names all eight. White space, final newlines, byte order marks and using order only. `--verify-no-changes` is clean for every project the eight name, and their fast tests pass. No ADR.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2d409bcf.
- 2026-12-24: Doing -> Done. CI run 51658024460 passed
