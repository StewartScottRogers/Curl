---
id: BL-6282
title: Port unit programs 1693, 3230, 3271 and 4782 (MQTT sends, multi timer, resolve override, Schannel shutdown) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitProgram.UnitLibrary/UnitPrograms.Transport.cs, Curl.Conformance.UnitProgram.UnitTests/UnitProgramsTransportTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6282 — Port unit programs 1693, 3230, 3271 and 4782 (MQTT sends, multi timer, resolve override, Schannel shutdown) and their cases to the ratchet

## Goal

Upstream cases test1693, test3230, test3271, test4782 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl has no port of unit1693 / unit3230 / unit3271 / unit4782.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1693: test1693 is skipped: Curl has no port of unit1693
  - test3230: test3230 is skipped: Curl has no port of unit3230
  - test3271: test3271 is skipped: Curl has no port of unit3271
  - test4782: test4782 is skipped: Curl has no port of unit4782
- curl 8.23.0 source to compare: tests/unit/unit1693.c, unit3230.c, unit3271.c, unit4782.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1693 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3230 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3271 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test4782 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: af120e49 8df9d763 5f73825d 04dfa31d 3e765149.
