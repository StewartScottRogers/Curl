---
id: BL-6284
title: Meet or exclude the Debug, TrackMemory, getrlimit and threaded-resolver features for cases 506, 518, 537, 558, 1716, 2209 and 2210
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamPlatformFeatureTable.cs, Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitTests/UpstreamCaseScreeningTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6284 — Meet or exclude the Debug, TrackMemory, getrlimit and threaded-resolver features for cases 506, 518, 537, 558, 1716, 2209 and 2210

## Goal

Upstream cases test506, test518, test537, test558, test1716, test2209, test2210 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl lacks (or must lack) a <features> feature the case names.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test506: test506 is skipped: the case needs Curl without the feature threaded-resolver
  - test518: test518 is skipped: Curl lacks the feature getrlimit
  - test537: test537 is skipped: Curl lacks the feature getrlimit
  - test558: test558 is skipped: Curl lacks the feature TrackMemory
  - test1716: test1716 is skipped: Curl lacks the feature Debug
  - test2209: test2209 is skipped: Curl lacks the feature Debug
  - test2210: test2210 is skipped: Curl lacks the feature Debug
- curl 8.23.0 source to compare: tests/data/test<n> <features> and tests/runtests.pl feature checks.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test506 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test518 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test537 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test558 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1716 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2209 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2210 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 31aa9dc8 e4dd4cf9 209695e7 3659a8d1 64b90ba7 d159dd25 ff4dd4c8 3e765149.
