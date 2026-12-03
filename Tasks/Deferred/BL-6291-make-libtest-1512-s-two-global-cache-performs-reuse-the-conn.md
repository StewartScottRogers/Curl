---
id: BL-6291
title: Make libtest 1512's two global-cache performs reuse the connection as curl does (case 1512)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary/Lib1512.cs, Curl.Api, Curl.Conformance.LibTest.UnitTests/Lib1512To1523Tests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6291 — Make libtest 1512's two global-cache performs reuse the connection as curl does (case 1512)

## Goal

Upstream cases test1512 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the second perform's request is sent twice / in the wrong order (GLOBAL CACHE over two easy performs).
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1512: test1512 fails: <verify><protocol> differs at byte 44 (line 4): expected "GET /path/15120002 HTTP/1.1\r\n", got the end 2: "Accept: */*\r\n" 3: "\r\n" - 4: "GET /path/15120002 HTTP/1.1\r\n" - 5: "Accept: */*\r\n" - 6: "\r\n" 
- curl 8.23.0 source to compare: tests/libtest/lib1512.c, lib/hostip.c (global DNS cache).
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test1512 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- 2026-12-03: Stopped on the coordinator's instruction. Upstream curl 8.23.0 disables test1512: tests/data/DISABLED line 45 lists it under "fnmatch differences are too common to make testing them sensible", so curl never runs it. Measured cause: lib1512 hands only the first handle the CURLOPT_RESOLVE entry, and in 8.23.0 CURLOPT_DNS_USE_GLOBAL_CACHE is a no-op (setopt.c "deprecated"; the DNS cache is per multi/share), so the second perform cannot resolve server.example.curl (exit 6) in curl as in Curl. A prototype honouring the option with an engine-wide cache passed the case, but was discarded unpushed. The gap item should measure excluded.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9ae77282 3e765149.
- 2026-12-03: Doing -> Deferred. Decided by Claude under Stewart's delegation: upstream 8.23.0 tests/data/DISABLED lists 1512, so curl never runs it; the gap item should measure excluded.
