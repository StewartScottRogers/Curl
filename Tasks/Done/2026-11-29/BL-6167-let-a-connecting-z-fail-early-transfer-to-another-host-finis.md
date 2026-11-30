---
id: BL-6167
title: Let a connecting -Z --fail-early transfer to another host finish past the abort delay, as curl reports it
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/ParallelRun.cs, Curl.Console/ParallelTransferAbort.cs, Curl.Console/ConnectWatchingTransferEvents.cs, Curl.Console/ParallelTransferMulti.cs, Curl.Console/CurlCommandRunner.ToolEasy.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6167 — Let a connecting -Z --fail-early transfer to another host finish past the abort delay, as curl reports it

## Goal

A `-Z --fail-early` transfer still connecting to another host when the first fails reports the same exit code as curl 8.22.0.

## Context

Found by BL-6163 (measured 2026-11-29, curl 8.22.0 Schannel, Windows):
`curl -Z --fail-early --parallel-max 2 -s -w 'x=%{xfer_id} n=%{urlnum} e=%{exitcode} t=%{time_total}\n' http://127.0.0.1:1/1 http://127.0.0.2:1/2 http://127.0.0.3:1/3`.
curl reports `n=1 e=7` after about 2 s; Curl aborts it after `ParallelRun.AbortDelay` (1 s, CGR-294) and
reports `e=42`. Measure whether curl's abort ever reaches a transfer that is still connecting (and
one waiting for a response) before changing the delay, and see ADR-1515.

## Acceptance criteria

- [x] The command line above gives the same exit codes per `%{urlnum}` as curl 8.22.0.
- [x] Focused unit tests in `Curl.Console.UnitTests` pin the behaviour, and the fast tests pass.

## Notes

- Measured curl 8.22.0 (Schannel): the abort never reaches a transfer in TCP connect, TLS handshake or SOCKS
  handshake; it reaches one awaiting an HTTP response, FTP greeting or proxy CONNECT reply at about 1 s, and one
  that connects after the abort as it connects. The delay stays 1 s (ADR-1517).
- Cause two: `ParallelTransferMulti` ended every waiting attempt when one aborted transfer's cancellation was thrown
  by the multi handle's perform; it now ends only the aborted ones.
- `touches` widened: the plan needed ToolEasy.cs, ParallelEnd.cs, ParallelTransferMulti.cs, CLAUDE.md and two new
  files. No task in Doing on origin/work/dark-factory named them; RunningTransferState.cs (BL-6159) and
  ParallelStart.cs (BL-6166) were avoided.
- Task command line and the stalled HTTP, HTTPS, FTP, proxy and SOCKS cases give curl's exit codes per urlnum.
  Report line order differs when a connecting transfer ends after an aborted one: filed as BL-6175.
- Quality run (Curl.Console) found one uncovered branch in `ParallelRun.HasAborted`; it was removed by
  simplifying the method (not measured again). Build clean, fast tests of all 115 projects pass.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 6bdf396e eba82372.
- 2026-11-29: Doing -> Done. A connecting -Z --fail-early transfer now finishes past the abort delay with its own result, as curl 8.22.0 reports it
