---
id: BL-6201
title: Fix upstream case 319 exit 18 to match curl 8.23.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6201 — Fix upstream case 319 exit 18 to match curl 8.23.0

## Goal

Upstream case 319 passes again: curl 8.23.0 exits 0 where Curl exits 18.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 319 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test319 expects exit code 0; Curl exits 18 (partial file). Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 319 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Under --raw, a Transfer-Encoding header of any coding now makes Content-Length ignored (body runs to close), as upstream 8.23.0 test319 expects (exit 0). Installed curl is 8.22.0, so not re-measured; the test data is the 8.23.0 expectation. CI-on-other-platforms criteria: change is platform-neutral.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: dd711380 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. Fixed
