---
id: BL-6176
title: Under -Z above --parallel-max 1, write the next transfer's --etag-save warning before the failure lines of transfers that end while it is set up
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelTransferQueue.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipOrderTests.cs, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] The repro's stderr lines come in curl 8.22.0's order (connect times aside), with its exit code.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the order with a handler whose transfers end at once.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Added to `touches`: `CurlCommandRunner.NoUrlTransfers.cs` (its held transfers report in turn too) and
  `Curl.Console/CLAUDE.md` (describes the order). No other task in Doing on origin/work/dark-factory named either.
- Measured curl 8.22.0 (2026-11-29, Windows), 8 runs each of `--parallel-max` 2 and 3 with 3, 4, 6 and 8 URLs
  before `--next`: one order every time, URLs-minus-max failure lines, the warning, then max failure lines.
- Fix (ADR-1522): a held transfer reports only in a turn `ParallelTransferQueue` gives, one per wait for a transfer
  to end. The built Curl.Console matched real curl's lines and exit code on 40 command lines (max 1, 2, 3, 5; 1, 3,
  4, 6, 8 URLs; with and without `--fail-early`; 3 runs each) and 4 with two `--etag-save` groups.
- Checks: new data-driven test (5 rows) in `CurlCommandRunnerParallelEtagSaveSkipOrderTests`; `dotnet build` clean,
  fast tests pass; `Measure-CodeQuality.ps1 -Library Curl.Console` reports 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9679cabb 9c022c66 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z above --parallel-max 1 the --etag-save warning follows as many failure lines as curl 8.22.0 writes (ADR-1522)
