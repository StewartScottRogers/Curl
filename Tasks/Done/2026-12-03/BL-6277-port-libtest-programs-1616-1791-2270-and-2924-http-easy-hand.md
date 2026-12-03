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
completed: 2026-12-03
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

- [x] upstream test1616 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test1791 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2270 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test2924 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- Ported lib1616, lib1791, lib2270 and lib2924 (one file each, one line each in LibTestPrograms.cs); cases 1616, 1791, 2270, 2924 each pass through the manual runner (`CURL_UPSTREAM_CASE=<n> ... TestCategory=Manual`: Passed 1, Failed 0) and are appended to PassingUpstreamCases.txt.
- test2270 needed a product fix: curl 8.23.0's `http_resume` refuses a POST, form or MIME post with a non-zero resume offset (CURLE_BAD_FUNCTION_ARGUMENT, "HTTP upload cannot be resumed"). `HttpProtocolHandler.ThrowIfRefused` now does that for a body post, and `ManagedEasyTransfer.ResumeFromOf` hands a negative offset to the handler for a body post (it was dropped before). Focused tests: HttpProtocolHandlerTests.UploadResume (3 cases), ManagedEasyTransferTests.ToolInputs (6 rows), Lib1616To2924Tests (15 tests).
- Ports leave out branches libcurl cannot reach (curl_easy_duphandle and curl_mime_init never fail; lib2270's easy_setopt jumps), as lib1662 does.
- Fast tests: Curl.Conformance.LibTest.UnitTests 1274, Curl.Original.Protocol.Http.UnitTests 2999, Curl.Engine.UnitTests 3380, Libcurl.UnitTests 1561, Curl.Conformance.UnitTests 4437 (ratchet), Curl.Console.UnitTests 3594, Curl.Api.UnitTests 1040: 0 failed. Whole-solution `dotnet build -warnaserror`: 0 warnings, 0 errors.
- Measure-CodeQuality.ps1 -Library Curl.Conformance.LibTest.UnitLibrary, Curl.Original.Protocol.Http.UnitLibrary, Curl.Engine.UnitLibrary: 0 failing members, 100% line and branch each.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 0521e81d 15a48617 27e81c8a 1c1035ef 3e765149.
- 2026-12-03: Doing -> Done. ported lib1616, lib1791, lib2270, lib2924; cases 1616, 1791, 2270, 2924 pass; HTTP body-post resume refused
