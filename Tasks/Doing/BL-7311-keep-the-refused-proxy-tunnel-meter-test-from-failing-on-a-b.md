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
completed:
---
# BL-7311 — Keep the refused proxy tunnel meter test from failing on a busy computer

## Goal

`Cgr242Tests.RunAsync_ProxyTunnelRefusedWith403_WritesTheMeterBeforeTheError` passes however slowly the test computer runs.

## Context

It failed once on Windows on 2026-12-24, in a full `Curl.Console.UnitTests` run beside other lanes' work, and passed in the next one. That run took 1 second for the test, and
standard error held a second progress row before the error line. The test runs the meter on `TimeProvider.System`, so a likely cause, not proven, is that
the meter's one second passed and it drew again.

## Acceptance criteria

- [ ] The test runs on a clock it controls, or in another way that a slow computer cannot change, and still pins the one zero row before curl's error line.
- [ ] The other tests of `Cgr242Tests` that count rows are safe in the same way.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 90b78d70 75fe0b75.
