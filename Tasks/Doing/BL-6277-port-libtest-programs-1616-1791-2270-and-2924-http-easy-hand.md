---
id: BL-6277
title: Port libtest programs 1616, 1791, 2270 and 2924 (HTTP easy-handle API cases) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib1616.cs, Curl.Conformance.LibTest.UnitLibrary/Lib1791.cs, Curl.Conformance.LibTest.UnitLibrary/Lib2270.cs, Curl.Conformance.LibTest.UnitLibrary/Lib2924.cs, Curl.Conformance.LibTest.UnitTests/Lib1616Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6277 — Port libtest programs 1616, 1791, 2270 and 2924 (HTTP easy-handle API cases) and their cases to the ratchet

## Goal

Upstream cases test1616, test1791, test2270, test2924 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1616: test1616 is skipped: libtest program not ported
  - test1791: test1791 is skipped: libtest program not ported
  - test2270: test2270 is skipped: libtest program not ported
  - test2924: test2924 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib1616.c, lib1791.c, lib2270.c, lib2924.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1616 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1791 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2270 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2924 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 0521e81d 15a48617 27e81c8a 1c1035ef 3e765149.
