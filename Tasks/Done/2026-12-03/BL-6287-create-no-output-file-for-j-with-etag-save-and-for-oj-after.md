---
id: BL-6287
title: Create no output file for -J with --etag-save and for -OJ after a CONNECT redirect (cases 3038 and 4656)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/TransferContextFactory.cs, Curl.Engine.UnitLibrary/HeaderLineTeeStream.cs, Curl.Engine.UnitTests, Curl.Console/RemoteHeaderNameStream.cs, Curl.Console.UnitTests/RemoteHeaderNameStreamTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6287 — Create no output file for -J with --etag-save and for -OJ after a CONNECT redirect (cases 3038 and 4656)

## Goal

Upstream cases test3038, test4656 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: a file the case expects is missing or created that must not be.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test3038: test3038 fails: <verify><file2> (test3038-ba6996b2871b470d9ee9c5babb2a84c8/etag3038) differs at byte 0 (line 1): expected "\"tag3038\"\n", got the end - 1: "\"tag3038\"\n" 
  - test4656: test4656 fails: <verify><file> (test4656-048eda4740c44e9cb07d596a257feb22/46560002) differs at byte 0 (line 1): expected "final destination\n", got the end - 1: "final destination\n" 
- curl 8.23.0 source to compare: src/tool_cb_hdr.c, src/tool_operate.c (-J / --etag-save / -O).
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test3038 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test4656 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- Cause 1 (3038): the -J stream held a head until its blank line and threw on the taken name before the --etag-save reader behind it saw the ETag line. TransferContextFactory now gives the -D/etag output each line first (HeaderLineTeeStream, dump then watcher), as curl writes -D and saves the ETag before opening the -J file. Existing engine test pinning watcher-before-dump updated to dump-first.
- Cause 2 (4656): the proxy CONNECT reply head (Content-Disposition: proxy-chosen.bin) named the -OJ file. RemoteHeaderNameStream now implements IConnectReplyHeadMarking and takes no name from a marked head; HeaderLineTeeStream passes the mark on to the body side too.
- Measured: both cases pass through the manual runner and the whole Conformance ratchet (2038 passed, 0 failed). Fast tests: Engine 3372, Console 3594, Libcurl 1561, Api 1040 passed, 0 failed. dotnet build 0 warnings, 0 errors. Measure-CodeQuality -Library Curl.Engine.UnitLibrary,Curl.Console: 0 failing members.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 97b09ca2 9954faf6 3e765149.
- 2026-12-03: Doing -> Done. Both cases pass; fix in header output order and CONNECT head handling
