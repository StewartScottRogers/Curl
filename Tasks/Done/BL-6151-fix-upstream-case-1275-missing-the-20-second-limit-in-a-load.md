---
id: BL-6151
title: Fix upstream case 1275 missing the 20-second limit in a loaded fast-test run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitTests/UpstreamConformanceTests.cs, Curl.Conformance.UnitLibrary/UpstreamTest1275Script.cs, Curl.Conformance.UnitTests/UpstreamTest1275ScriptTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6151 — Fix upstream case 1275 missing the 20-second limit in a loaded fast-test run

## Goal

The ratchet's run of upstream case 1275 passes in a loaded fast-test run, not only alone.

## Context

Found by BL-6148 on 2026-11-29. In a whole-solution run of the fast tests,
`UpstreamCase_RunThroughCurl_HoldsTheRatchet (test1275)` in `Curl.Conformance.UnitTests`
failed after 40 s with `curl did not finish within 20 seconds`. Run alone
(`--filter "Name~test1275"`) it passed in 801 ms. It was the only failure of the run.
Start at `Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:124` and find what the
case waits on under load before changing any limit.

## Acceptance criteria

- [x] The Notes name what made case 1275 miss the limit under load.
- [x] Upstream case 1275 passes in a whole-solution fast-test run, and `Curl.Conformance.UnitTests` passes.

## Notes

- Cause: case 1275 waits on file reads. `UpstreamTest1275Script.Check` opened, one at a time,
  every `*.md` file under `bin/.../CurlTestCases`: 1,743 of them, since the test project copies
  upstream's docs both to `CurlTestCases/docs` and `CurlTestCases/Original/docs`. The first
  read of a newly written file costs milliseconds on Windows (probably the real-time antivirus
  scan; not verified), against well under 0.1 ms once read, which is why the case passed alone.
- Measured with temporary timing in `Check` during a whole-solution fast run: 14.0 s wall, of
  which 13.5 s was reading and 0.33 s the regex check; thread pool at 33 to 34 threads. A little
  more load puts that past 20 s, and the second attempt too (the 40 s BL-6148 saw).
- Measured on fresh temporary copies of the 939 source-tree Markdown files: first read one at a
  time 14,679 ms and 5,136 ms; 16 at once 563 ms and 369 ms; already read, 18 to 72 ms.
- Fix: `Check` reads up to 16 files at once, then checks them in ordinal path order as before.
  The 20-second limit is unchanged, so `UpstreamConformanceTests.cs` needed no edit.
  `Parallel.For`: the calling thread reads too, so a busy pool slows it but cannot stall it.
  No ADR: test harness only, no behaviour decision.
- Added to `touches` (no task in Doing names them): `UpstreamTest1275Script.cs` and its tests.
- Verified: build 0 warnings, `dotnet format --verify-no-changes` clean, fast tests 59,494
  passed, 366 skipped, 0 failed (`Curl.Conformance.UnitTests` 4,387 passed, 94 skipped), and
  `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary` 0 failing members. The files
  in `bin` had been read by the earlier run, so that run does not repeat the first-read cost;
  the fresh-copy measurement above is the evidence for it.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 1e5cf90c b3cd766a.
- 2026-11-29: Doing -> Done. Case 1275 reads the Markdown files 16 at once, so their first-read cost no longer outruns the 20-second limit
