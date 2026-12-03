---
id: BL-6281
title: Port unit programs 1664, 3211 and 4781 (strparse, set helpers, date parsers) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitProgram.UnitLibrary/UnitPrograms.ToolParsers.cs, Curl.Conformance.UnitProgram.UnitTests/UnitProgramsParsersTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6281 — Port unit programs 1664, 3211 and 4781 (strparse, set helpers, date parsers) and their cases to the ratchet

## Goal

Upstream cases test1664, test3211, test4781 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl has no port of unit1664 / unit3211 / unit4781.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1664: test1664 is skipped: Curl has no port of unit1664
  - test3211: test3211 is skipped: Curl has no port of unit3211
  - test4781: test4781 is skipped: Curl has no port of unit4781
- curl 8.23.0 source to compare: tests/unit/unit1664.c, unit3211.c, unit4781.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1664 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3211 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test4781 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9a09f9a6 a6e0d1f3 fd24de5b 3e765149.
