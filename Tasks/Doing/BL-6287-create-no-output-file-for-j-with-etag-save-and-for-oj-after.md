---
id: BL-6287
title: Create no output file for -J with --etag-save and for -OJ after a CONNECT redirect (cases 3038 and 4656)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EngineToolTransferOutputs.cs, Curl.Engine.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed:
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

- [ ] upstream test3038 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test4656 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 97b09ca2 9954faf6 3e765149.
