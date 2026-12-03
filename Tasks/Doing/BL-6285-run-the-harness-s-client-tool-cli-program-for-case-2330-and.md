---
id: BL-6285
title: Run the harness's <client><tool> cli program for case 2330 and the <precheck> perl line for case 3500
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitLibrary/UpstreamCaseRunner.cs, Curl.Conformance.UnitTests/UpstreamCaseRunnerTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6285 — Run the harness's <client><tool> cli program for case 2330 and the <precheck> perl line for case 3500

## Goal

Upstream cases test2330, test3500 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the harness does not act on <client><tool> cli_ev_download (2330) and does not interpret the <client><precheck> line perl .../libtest/test3500.pl (3500).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2330: test2330 is skipped: the harness does not act on <client><tool>
  - test3500: test3500 is skipped: the harness does not interpret the <client><precheck> line perl Z:/repos/Curl.lanes/lane-4/Curl.Conformance.UnitTests/bin/Debug/net10.0/CurlTestCases/Original/libtest/test3500.pl test3500-186415449e87497da52b6...
- curl 8.23.0 source to compare: tests/data/test2330, tests/data/test3500, tests/libtest/cli_ev_download.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test2330 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3500 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 1b16a4ba f4df14bf 3e765149.
