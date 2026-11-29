---
id: BL-6166
title: Under -Z, set up a transfer past the first batch when curl does, so its --etag-save warning comes before the last running transfer's failure line
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipOrderTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6166 — Under -Z, set up a transfer past the first batch when curl does, so its --etag-save warning comes before the last running transfer's failure line

## Goal

Under `-Z`, the `--etag-save` warning of a transfer past the first batch is written where curl 8.22.0 writes it
among the other transfers' failure lines.

## Context

Measured by BL-6156 (2026-11-29, Windows, once; `/ucrt64/bin/curl.exe` 8.22.0), nothing listening on port 1, with
`-Z --parallel-max 1 U/a U/b U/c --next --etag-save nodir/x U/d`:
- curl's stderr after the progress meter: `curl: (7)` (a), `curl: (7)` (b), `Warning: Failed creating file for
  saving etags: "nodir/x". Skip this transfer`, `curl: (7)` (c). Exit 7.
- Curl's: `curl: (7)` three times, then the warning. Exit 7.

curl sets a transfer up as soon as the one before it starts; Curl sets it up once a slot is free
(`StartInFreeSlotAsync` in `Curl.Console/CurlCommandRunner.ParallelStart.cs`). Measure other `--parallel-max`
values first.

## Acceptance criteria

- [ ] The repro's stderr lines come in curl 8.22.0's order (connect times aside), with its exit code.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the order.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9679cabb 6a7dee18 3d836d5e.
