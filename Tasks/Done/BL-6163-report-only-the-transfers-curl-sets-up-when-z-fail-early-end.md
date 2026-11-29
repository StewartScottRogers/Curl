---
id: BL-6163
title: Report only the transfers curl sets up when -Z --fail-early ends a run, with %{xfer_id} -1 for the skipped one
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CurlCommandRunner.WriteOut.cs, Curl.Console/CurlCommandRunner.ConnectionIds.cs, Curl.Console/CurlCommandRunner.ParallelHostWait.cs, Curl.Console/ParallelRun.cs, Curl.Console/ParallelHostQueue.cs, Curl.Console/RunningTransferState.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyReportTests.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6163 — Report only the transfers curl sets up when -Z --fail-early ends a run, with %{xfer_id} -1 for the skipped one

## Goal

`curl -Z --fail-early` reports the same transfers, with the same `-w` values, as curl 8.22.0 when a failure ends the run before the later URLs start.

## Context

Found by BL-6157 (measured 2026-11-29, Git for Windows curl 8.22.0 Schannel, port 1 refusing):
`-Z --fail-early --parallel-max 1 -s -w 'x=%{xfer_id} c=%{conn_id} n=%{urlnum} e=%{exitcode} s=[%{scheme}]\n' U/1 U/2 U/3 U/4`.
curl prints two lines, `x=0 c=0 n=0 e=7 s=[http]` and `x=-1 c=-1 n=1 e=7 s=[]` (`%{url}` `U/2`, `%{errormsg}`
`Could not connect to server`): only the `--parallel-max` plus one transfers it set up. Curl prints four lines,
`x=1 c=1`, `x=2 c=2`, `x=3 c=3` with `s=[http]` for the skipped ones. `-1` was measured only for the second line here:
measure larger `--parallel-max`, `--next` groups and a `-Z` run of more transfers before pinning, and check
ADR-0127 rows 12 and 13, which `ReportSkippedAsync` implements. See `DeferReportOfEarlyFailure`.

## Acceptance criteria

- [x] The command line above, and one with `--parallel-max 2` and five URLs, give the same `-w` lines as curl 8.22.0.
- [x] Focused unit tests in `Curl.Console.UnitTests` pin the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The run cut off before this one had left no change in the working tree; this run did the work.
- Measured (curl 8.22.0, ucrt64): `--parallel-max` 1, 2, 3, default, `--next` groups and a glob. curl
  reports the added transfers and one more, which prints `x=-1 c=-1`, no scheme or Referer, and
  `%{url_effective}` as given. Decisions in ADR-1515.
- `--parallel-max 2` also needed the same-host waiter to connect (Curl reported it as exit 42), so
  `ParallelHostQueue` and `ParallelHostWait` changed too. `touches` widened; no task in Doing on the
  shared branch named any added file.
- Compared Curl's built `curl.exe` with real curl for `--parallel-max` 1, 2 and 3: same lines (the
  default limit with same-host URLs was fixed by the same queue change).
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members.
- Unit tests are platform-neutral (fake handler, no sockets or files).
- Left to BL-6167: a connecting transfer to another host is aborted after 1 s here, curl lets it fail (7).
  A fatal failure without `--fail-early` was not measured and is unchanged.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: fc71c434 6c3d3e11 3d836d5e.
- 2026-11-29: Doing -> Done. -Z --fail-early reports only the transfers curl sets up, the extra one with xfer_id -1; same-host waiters connect (ADR-1515).
