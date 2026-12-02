---
id: BL-6186
title: Print num_connects 1 for a -Z --fail-early transfer aborted as it connects
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6182]
touches: [Curl.Console/ConnectWatchingTransferEvents.cs, Curl.Console/ParallelTransferAbort.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-12-02
---
# BL-6186 — Print num_connects 1 for a -Z --fail-early transfer aborted as it connects

## Goal

A `-Z --fail-early` transfer aborted as it connects prints `%{num_connects}` 1, as curl 8.22.0 does.

## Context

Found by BL-6182 (measured 2026-11-29, curl 8.22.0, Windows; ADR-1525 "Not covered").
`-Z -sS --etag-save nodir/x 'U/{a,a2}' --next -sS --fail-early -w '%{num_connects} %{exitcode}\n' U/b --next -sS U/d`
against a loopback server answering after 200 ms prints `1 42` for `U/b`'s transfer in curl; Curl prints `0 42`.
Start at `Curl.Console/ConnectWatchingTransferEvents.cs` and `CurlCommandRunner.ParallelEnd.cs` (`AbortedResultOf`).

## Acceptance criteria

- [x] The command line above gives the same stdout, stderr and exit code as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

A transfer that connects after the run failed early is marked (`RunningTransferState.ConnectedAfterEarlyFailure`) and its aborted result reports `ConnectionCount` 1, so `%{num_connects}` prints 1 as curl 8.22.0 does (loopback command line verified by the unit test, not re-run against real curl). Curl.Console quality run: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: af9699bf 6062d7e5 3d836d5e.
- 2026-12-02: Doing -> Done. num_connects 1 for a -Z --fail-early transfer aborted as it connects
