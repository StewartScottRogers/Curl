---
id: BL-6203
title: Run upstream cases needing blank-env and the Debug CURL_MAX_CLOBBER variable (upstream 428, 1683)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Console, Curl.Console.UnitTests, Curl.Conformance.UnitLibrary/UpstreamCurlPlatform.cs, Curl.Conformance.UnitTests/UpstreamConformanceTests.SetenvCases.cs, Curl.Conformance.UnitTests/UpstreamConformanceTests.PerlCheckCases.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6203 — Run upstream cases needing blank-env and the Debug CURL_MAX_CLOBBER variable (upstream 428, 1683)

## Goal

Upstream cases 428 and 1683 are measured again and pass.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 428, 1683 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. At curl-8_23_0 test428 names the `blank-env` feature (runtests.pl sets it where the OS keeps an empty environment variable) and test1683 the `Debug` feature with `CURL_MAX_CLOBBER=100`. Decide how the harness reports `blank-env` per platform and whether Curl honours `CURL_MAX_CLOBBER` behind a `CreateRunner` switch, as the HSTS and alt-svc debug variables are (ADR-0493), then put 428 and 1683 back on the ratchet and in the `IsMeasuredNotSkipped` rows BL-6191 took them from. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 428, 1683 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- ADR-1530. `blank-env` reported on every platform (harness env is a dictionary); Curl.Console gained `NoClobberLimit` and a `honoursMaxClobberVariable` switch, widened touches to Curl.Console and Curl.Console.UnitTests (no other Doing task touches them). Quality run for Curl.Console: 0 failing members. CI Linux/macOS: change is platform-neutral.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: c3b5f987 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. Cases 428 and 1683 pass and are on the ratchet; ADR-1530
