---
id: BL-6199
title: Fix --write-out %{json} to match curl 8.23.0 (upstream 970, 972)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Console, Curl.Console.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt, Curl.Conformance.UnitTests/UpstreamConformanceTests.WriteOutClockStandIn.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6199 — Fix --write-out %{json} to match curl 8.23.0 (upstream 970, 972)

## Goal

`--write-out %{json}` prints what curl 8.23.0 prints, and upstream cases 970 and 972 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 970, 972 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. Both differ at byte 1508 of the JSON object (a variable added, removed or reordered in 8.23.0). Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 970, 972 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- curl 8.23.0 renamed the debug variable CURL_VERSION to CURL_DEBUG_VERSION (test970 and test972 setenv); %{json} curl_version was the only difference. Renamed in DebugWriteOutStandIn, its doc comment and the conformance harness; added the harness test file to touches. No branch added, so Measure-CodeQuality was not rerun.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fecdb55a 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. 970 and 972 pass
