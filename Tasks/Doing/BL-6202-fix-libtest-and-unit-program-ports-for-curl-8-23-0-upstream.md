---
id: BL-6202
title: Fix libtest and unit program ports for curl 8.23.0 (upstream 1481, 1554, 1605, 1627, 1662)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Conformance.LibTest.UnitLibrary, Curl.Conformance.LibTest.UnitTests, Curl.Conformance.UnitProgram.UnitLibrary, Curl.Conformance.UnitProgram.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed:
---
# BL-6202 — Fix libtest and unit program ports for curl 8.23.0 (upstream 1481, 1554, 1605, 1627, 1662)

## Goal

The ported libtest and unit programs behave as curl 8.23.0's, and upstream cases 1481, 1554, 1605, 1627 and 1662 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 1481, 1554, 1605, 1627, 1662 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test1481's `--libcurl` source differs at line 17; lib1554's stdout gets `-] Mutex lock CONNECT` lines before `run 1:`; test1605 now runs `lib1605`, which is not ported; test1627 expects `541 invokes` where the port prints 547; test1662 now names the `Debug` feature. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [ ] Upstream cases 1481, 1554, 1605, 1627, 1662 pass and are back on `PassingUpstreamCases.txt`.
- [ ] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 87f4b80c 02de8c5f 44447f62.
