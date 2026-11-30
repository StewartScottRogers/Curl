---
id: BL-6176
title: Under -Z above --parallel-max 1, write the next transfer's --etag-save warning before the failure lines of transfers that end while it is set up
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelTransferQueue.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipOrderTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6176 — Under -Z above --parallel-max 1, write the next transfer's --etag-save warning before the failure lines of transfers that end while it is set up

## Goal

Under `-Z` with `--parallel-max` above 1, transfers ending at nearly the same moment report in curl 8.22.0's
order around the next transfer's `--etag-save` warning.

## Context

Measured by BL-6166 (2026-11-29, Windows, once; curl 8.22.0), nothing listening on port 1, with
`-Z --parallel-max 2 U/a U/b U/c U/d --next --etag-save nodir/x U/e`: curl writes `7`, `7`, the warning, `7`, `7`;
Curl writes `7`, `7`, `7`, the warning, `7` (likewise one failure line late with five and seven URLs). With
`--parallel-max 1` the orders agree. Each connect fails in about a millisecond, so a transfer already running
ends and reports while the next one is set up; curl handles one ended transfer at a time and sets the next one up
between two (ADR-1518). See `PerformPermissionOf` in `Curl.Console/CurlCommandRunner.ParallelStart.cs` and
`ParallelTransferQueue.HoldAddedTransfer`; holding a report, not only a perform, while a transfer is held is one
way. Measure real curl more than once first: its order may vary between runs.

## Acceptance criteria

- [ ] The repro's stderr lines come in curl 8.22.0's order (connect times aside), with its exit code.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the order with a handler whose transfers end at once.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9679cabb 9c022c66 3d836d5e.
