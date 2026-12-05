---
id: BL-6293
title: Return an RTSP OPTIONS response body to the program as curl does (case 657, libtest 567)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Rtsp.UnitLibrary, Curl.Original.Protocol.Rtsp.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6293 — Return an RTSP OPTIONS response body to the program as curl does (case 657, libtest 567)

## Goal

Upstream cases test657 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the program's stdout differs from <reply><data>: the body 'No-More: sessions' is not received.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test657: test657 fails: the program's stdout against <reply><data> differs at byte 127 (line 7): expected "No-More: sessions\n", got the end 5: "Content-Length: 18\n" 6: "\n" - 7: "No-More: sessions\n" 
- curl 8.23.0 source to compare: tests/libtest/lib567.c, lib/rtsp.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test657 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes
Cause: curl 8.23.0 returns an OPTIONS reply's body to the program unless CURLOPT_NOBODY is set (cases 657 and 1688); the handler discarded it. Fix: RtspRequestPlan.WritesReplyBody(noBody) now includes a libcurl OPTIONS without NoBody; Lib567 sets CURLOPT_NOBODY for case 1688 (as its name says). Tool OPTIONS * still discards (ADR-0169).
Measured: manual runner passes 657, 1688 and 567; rtsp ratchet 11 passed, 1 skipped; Rtsp.UnitTests 383 passed (6 platform skips); Conformance.LibTest.UnitTests 1254 passed; solution build 0 warnings 0 errors; Measure-CodeQuality.ps1 for Rtsp and Conformance.LibTest libraries: 0 failing members. Source of rtsp.c was not available locally; behaviour inferred from the cases' expected output.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 025e9e5d 3e765149.
- 2026-12-03: Doing -> Done. Fixed; test657 passes and is listed
