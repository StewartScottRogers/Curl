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
completed: 2026-12-03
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

- [x] upstream test1451 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1989 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2380 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3595 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3596 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Ran each of cases 1451, 1989, 2380, 3595 and 3596 through the manual runner (CURL_UPSTREAM_CASE=n): all Passed; the five are appended to PassingUpstreamCases.txt and the Conformance ratchet passes (2043 passed, 125 skipped, 0 failed). Ports Lib1451 (checks only on Windows, as upstream compiles them), Lib1989, Lib2380 (the build without setrlimit: succeeds at once), Lib3595, Lib3596. Lib3596 needed product changes in Libcurl: CurlMimePart.SetDataCallback takes the free callback, CurlMime.Dispose frees nested handles and calls each free callback once, a MIME post nested past 40 levels (MAX_MIME_LEVELS) makes Perform answer TooLarge, and CurlEasy.DupHandleOrNull answers null there (DupHandle throws). Focused tests: Lib1451/1989/2380/3595/3596 tests in Curl.Conformance.LibTest.UnitTests (1274 passed), CurlMimeFreeTests and CurlEasyMimeDepthTests in Libcurl.UnitTests (1577 passed, 1 skipped); Curl.Conformance.UnitProgram.UnitTests 304 passed. dotnet build clean. Quality: Measure-CodeQuality.ps1 over -Library Curl.Conformance.LibTest.UnitLibrary and Libcurl reaches the whole solution, so I ran the two test projects with the script collector and scored with -SkipTestRun: Libcurl 0 failing members; LibTest library 0 failing in my files, the only 2 failing are Lib553.cs:61 and Lib2032.cs:261 lambdas that only Curl.Conformance.UnitTests cases reach (not part of that restricted run).

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: c5494c20 5cd44737 a7a554e1 69d280cc 6504af28 3e765149.
- 2026-12-03: Doing -> Done. All five upstream cases pass through the manual runner and are on the ratchet; gates measured.
