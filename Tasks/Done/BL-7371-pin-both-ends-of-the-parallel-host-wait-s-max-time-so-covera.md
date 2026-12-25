---
id: BL-7371
title: Pin both ends of the parallel host wait's --max-time so coverage does not depend on timing
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7371 — Pin both ends of the parallel host wait's --max-time so coverage does not depend on timing

## Goal

Every fast test run covers both ways `WaitForHostWithinMaxTimeAsync` ends a `-Z` transfer with exit 28, whatever the timing.

## Context

CI run 51724573188 (11e9179c6c, only FTP test changes) failed in its quality job alone: `CurlCommandRunner.WaitForHostWithinMaxTimeAsync` had 90.48% line coverage, lines 115 and 116 of `CurlCommandRunner.ParallelHostWait.cs` uncovered. Run 51723002546 before it passed with the same product code. Lines 115-116 are the catch for a wait `-m` cancels; which way the existing test ends depends on which timer fires first.

## Acceptance criteria

- [x] A focused test in `Curl.Console.UnitTests` reaches lines 115-116 every time, and one reaches lines 124-125 every time; run alone with coverage 20 times each, the lines are covered in all 20.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f4c77506.

Session lane 2, 2026-12-24.
- New test `Cgr109Tests.RunAsync_MaxTimePassesWhileTheHostIsStillBusy_CancelsTheWaitAndTimesOut` always reaches the catch (lines 115-116): only the waiting transfer has `-m`, and the first holds the host until the waiter has ended. Lines 124-125 are reached by the existing `RunAsync_HostFreedAfterMaxTimePassed_TimesOutTheWaiterWithoutConnecting`, so no new test was needed for them.
- Each run alone with coverage: lines 115,116 covered and passed in 20 of 20 runs; lines 124,125 covered and passed in 20 of 20 runs (2 hits a line in the report).
- With the catch filter inverted the new test hangs and the 60 s blame limit fails it.
- Curl.Console.UnitTests 4024 passed, 43 skipped; Curl.Conformance.UnitTests 4713 passed, 1 skipped; format clean. No product code changed, so the quality gate was not re-measured.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
