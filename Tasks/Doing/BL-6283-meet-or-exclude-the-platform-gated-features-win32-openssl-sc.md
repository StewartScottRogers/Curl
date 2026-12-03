---
id: BL-6283
title: Meet or exclude the platform-gated features win32, OpenSSL, Schannel and SSLS-EXPORT for cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207 and 2502
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamPlatformFeatureTable.cs, Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitTests/UpstreamCaseScreeningTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6283 — Meet or exclude the platform-gated features win32, OpenSSL, Schannel and SSLS-EXPORT for cases 1517, 1582, 1587, 1678, 1689, 2072, 2095, 3207 and 2502

## Goal

Upstream cases test1517, test1582, test1587, test1678, test1689, test2072, test2095, test3207, test2502 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the case is skipped or listed for another platform because of a <features> line (Windows run: win32, OpenSSL, Schannel, SSLS-EXPORT; 2502 is not held on Windows because Schannel's revocation check fails on the generated CA).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1517: test1517 is on PassingUpstreamCases.txt and runs only on another platform: the case needs Curl without the feature win32
  - test1582: test1582 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature OpenSSL
  - test1587: test1587 is skipped: Curl lacks the feature OpenSSL
  - test1678: test1678 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature SSLS-EXPORT
  - test1689: test1689 is skipped: the case needs Curl without the feature win32
  - test2072: test2072 is on PassingUpstreamCases.txt and runs only on another platform: the case needs Curl without the feature win32
  - test2095: test2095 is skipped: the case needs Curl without the feature Schannel
  - test3207: test3207 is on PassingUpstreamCases.txt and runs only on another platform: Curl lacks the feature OpenSSL
  - test2502: Not held on Windows: the Schannel build's revocation check under --cacert fails on the generated test CA, which names no revocation endpoint (curl: (60) schannel: the revocation status is unknown), as curl 8.23.0's Schannel build ...
- curl 8.23.0 source to compare: tests/data/test<n> <features> and tests/runtests.pl feature checks.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1517 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1582 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1587 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1678 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1689 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2072 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2095 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test3207 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2502 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e910d217 7a88ae01 ab66c9dd d0b68372 c40926ca cc9c7472 7ea2cb06 ffb730d0 264523fe 3e765149.
