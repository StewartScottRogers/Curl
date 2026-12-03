---
id: BL-6280
title: Port libtest programs 1451, 1989, 2380, 3595 and 3596 (mprintf, curl_url_dup and mime internals) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib1451.cs, Curl.Conformance.LibTest.UnitLibrary/Lib1989.cs, Curl.Conformance.LibTest.UnitLibrary/Lib2380.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3595.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3596.cs, Curl.Conformance.LibTest.UnitTests/Lib1451Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6280 — Port libtest programs 1451, 1989, 2380, 3595 and 3596 (mprintf, curl_url_dup and mime internals) and their cases to the ratchet

## Goal

Upstream cases test1451, test1989, test2380, test3595, test3596 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1451: test1451 is skipped: libtest program not ported
  - test1989: test1989 is skipped: libtest program not ported
  - test2380: test2380 is skipped: libtest program not ported
  - test3595: test3595 is skipped: libtest program not ported
  - test3596: test3596 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib1451.c, lib1989.c, lib2380.c, lib3595.c, lib3596.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1451 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1989 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2380 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3595 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3596 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: c5494c20 5cd44737 a7a554e1 69d280cc 6504af28 3e765149.
