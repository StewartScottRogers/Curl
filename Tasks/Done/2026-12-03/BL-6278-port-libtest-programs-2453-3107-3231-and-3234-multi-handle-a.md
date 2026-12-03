---
id: BL-6278
title: Port libtest programs 2453, 3107, 3231 and 3234 (multi handle and CONNECT_ONLY cases) and cases 2453, 3107 and 3231 to 3234 to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3107.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3231.cs, Curl.Conformance.LibTest.UnitLibrary/Lib3234.cs, Curl.Conformance.LibTest.UnitTests/Lib3231Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6278 — Port libtest programs 2453, 3107, 3231 and 3234 (multi handle and CONNECT_ONLY cases) and cases 2453, 3107 and 3231 to 3234 to the ratchet

## Goal

Upstream cases test2453, test3107, test3231, test3232, test3234 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: libtest program not ported (lib3231 serves 3231 and 3232).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2453: test2453 is skipped: libtest program not ported
  - test3107: test3107 is skipped: libtest program not ported
  - test3231: test3231 is skipped: libtest program not ported
  - test3232: test3232 is skipped: libtest program not ported
  - test3234: test3234 is skipped: libtest program not ported
- curl 8.23.0 source to compare: tests/libtest/lib2453.c, lib3107.c, lib3231.c, lib3234.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test2453 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3107 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3231 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3232 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3234 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Cases 2453, 3107, 3231, 3232 and 3234 each report Passed: 1 through the manual runner and are on PassingUpstreamCases.txt. Decisions in ADR-1537: TransfersDone counts unread completion messages; a finished connect-only entry holds its host and total connection slot; a CURLOPT_SHARE change forgets a connect-only connection; Libcurl gains CurlMultiNotifyCallback with an internal CurlEasy for InfoRead. Fast tests: LibTest 1326, Engine 3383, Libcurl 1566, Api 1040, Conformance 4438, Console 3594, Mcp 665, all green; whole-solution dotnet build 0 warnings, 0 errors. Measure-CodeQuality.ps1: Curl.Conformance.LibTest.UnitLibrary, Libcurl, Curl.Engine.UnitLibrary and Curl.Api.UnitLibrary all 0 failing members, 100% line and branch, worst CRAP 10.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: a5716fae 17886947 039c48cf e44eccc5 63f779b1 3e765149.
- 2026-12-03: Doing -> Done. Cases 2453 3107 3231 3232 3234 pass and are on the ratchet
