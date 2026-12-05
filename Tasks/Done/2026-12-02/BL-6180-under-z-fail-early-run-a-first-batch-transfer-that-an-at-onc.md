---
id: BL-6180
title: Under -Z --fail-early, run a first-batch transfer that an at-once failure keeps from starting, as curl runs it
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyFirstBatchTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6180 — Under -Z --fail-early, run a first-batch transfer that an at-once failure keeps from starting, as curl runs it

## Goal

A `-Z --fail-early` run whose first transfer fails at once reports the rest of its first batch with the same codes and in the same order as curl 8.22.0.

## Context

Found by BL-6175 (measured 2026-11-29, curl 8.22.0 Schannel, Windows; ADR-1519). With `127.0.0.1:1` refusing at once:
`curl -Z --fail-early -sS -m 5 -w 'n=%{urlnum} e=%{exitcode}\n' http://127.0.0.1:1/0 http://127.0.0.1:1/1 <silent listener>/2 <another silent listener>/3 http://127.0.0.2:1/4`
curl prints n=0 e=7, n=1 e=7, n=2 e=42, n=3 e=42, n=4 e=7 (its own connect failure). In one of two runs Curl printed n=3 e=7 and
n=4 e=7 with `Could not connect to server`: `/0` failed before `/3` and `/4` were started, so
`CurlCommandRunner.DeferReportOfEarlyFailure` skipped them (ADR-1515, decision 2), where curl has added every transfer
within `--parallel-max` before it performs any.

## Acceptance criteria

- [x] A transfer within `--parallel-max` in the first batch, not yet started when an earlier one fails under `--fail-early`, is aborted with 42 or ends with its own connect result, as curl 8.22.0 reports it, pinned by a unit test with a first transfer that fails synchronously.
- [x] The fast tests pass.

## Notes

- Fix: `StartInFreeSlotAsync` now keeps a transfer from starting only when it is past `--parallel-max`, or the
  failure is fatal without `--fail-early` (`IsKeptFromStartingByEarlyFailure`); ADR-1524 replaces ADR-1515
  decision 2. `ParallelRun.cs` needed no change.
- Pinned by `CurlCommandRunnerParallelFailEarlyFirstBatchTests` (the measured five-URL order from Context,
  `--parallel-max 2`, and a transfer waiting for another host). Curl's behaviour was taken from the
  measurements in Context and ADR-1519; not re-measured.
- Added `Curl.Console/CLAUDE.md` to `touches`: its `-Z` paragraph described the old behaviour. No task in
  Doing on `origin/work/dark-factory` (BL-6184) names it.
- 2026-11-29: `dotnet build` clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Console` 0 failing
  members. The tests are platform-neutral (fake handler, manual clock).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: e47391a5 385a9d14.
- 2026-11-29: Doing -> Done. -Z --fail-early starts the whole first --parallel-max batch even when the first transfer fails at once (ADR-1524)
