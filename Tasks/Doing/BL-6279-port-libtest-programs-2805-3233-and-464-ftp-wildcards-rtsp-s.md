---
id: BL-6279
title: Port libtest programs 2805, 3233 and 464 (FTP wildcards, RTSP session id, resolver start callback) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2805.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3233.cs, Curl.Conformance.LibTest.UnitLibrary/Lib464.cs, Curl.Conformance.LibTest.UnitTests/Lib2805Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
---
# BL-6279 — Port libtest programs 2805, 3233 and 464 (FTP wildcards, RTSP session id, resolver start callback) and their cases to the ratchet

## Goal

Upstream cases test2805, test3233, test464 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2805: test2805 is skipped: libtest program not ported
  - test3233: test3233 is skipped: libtest program not ported
  - test464: test464 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib2805.c, lib3233.c, lib464.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test2805 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3233 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test464 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9634a4df a597ec72 aa8e2f97 3e765149.
