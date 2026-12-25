---
id: BL-7311
title: Keep the refused proxy tunnel meter test from failing on a busy computer
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/Cgr242Tests.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7311 — Keep the refused proxy tunnel meter test from failing on a busy computer

## Goal

`Cgr242Tests.RunAsync_ProxyTunnelRefusedWith403_WritesTheMeterBeforeTheError` passes however slowly the test computer runs.

## Context

It failed once on Windows on 2026-12-24, in a full `Curl.Console.UnitTests` run beside other lanes' work, and passed in the next one. That run took 1 second for the test, and
standard error held a second progress row before the error line. The test runs the meter on `TimeProvider.System`, so a likely cause, not proven, is that
the meter's one second passed and it drew again.

## Acceptance criteria

- [x] The test runs on a clock it controls, or in another way that a slow computer cannot change, and still pins the one zero row before curl's error line.
- [x] The other tests of `Cgr242Tests` that count rows are safe in the same way.

## Notes

- Cause, proven: the meter draws a further row for every second the run's clock passes; with a clock that adds 1.1 s per reading the test wrote five rows. It now runs through the dialing runner on a `ManualTimerTimeProvider` that never advances.
- The other test of the class (SMTP) pins only the start and the end of standard error, so further rows cannot fail it.
- Commit: the test(console) BL-7311 commit. Console unit tests 4012 passed, 43 skipped; dotnet format clean.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 90b78d70 75fe0b75.
- 2026-12-24: Doing -> Done. CI run 51662325923 passed
