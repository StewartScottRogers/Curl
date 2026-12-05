---
id: BL-6182
title: Under -Z --fail-early, send no request for a transfer a first-batch failure aborts before it connects
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Console/ParallelRun.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs, Curl.Console/ParallelTransferAbort.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs, Curl.Console/CLAUDE.md, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6182 — Under -Z --fail-early, send no request for a transfer a first-batch failure aborts before it connects

## Goal

When a first-batch transfer fails at once under `-Z --fail-early`, Curl aborts the others when curl
8.22.0 does, so a transfer curl never sends a request for sends none.

## Context

Found by BL-6172 (measured 2026-11-29, curl 8.22.0, Windows; ADR-1509 "Not copied").
`-Z -sS --etag-save nodir/x '<url>/{a,a2}' --next -sS --fail-early <url>/b --next -sS <url>/d` against
a loopback server answering after 200 ms: curl sends no request, reports the transfers with no URL and
then `curl: (42)` for the running one. Curl sends the request and keeps the response, because it aborts
about a second after the failure (ADR-0127); with a 3000 ms answer the output is the same as curl's.
BL-6167 (ADR-1517) holds the abort off while a transfer connects: measure both before changing either.

## Acceptance criteria

- [x] The command line above gives the same requests, stdout, stderr and exit code as curl 8.22.0 with a 200 ms answer.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 (curl 8.22.0, Schannel) with `Record-CurlExchange.ps1 -Connections 4
  -ResponseDelayMilliseconds 200`: curl and the Debug `curl.exe` both send 0 request bytes, write empty
  stdout, `curl: (3) No URL set` twice then the `(42)` line, and exit 3.
- Two causes (ADR-1525): the abort waited a second even for a connect that ended after the failure, and a
  loopback connect and its request could finish before the no-URL transfer after it had started. Fixed by
  aborting as such a connect ends, and by starting a first batch's no-URL `--fail-early` transfers first.
- Starting them first moved their `-w` lines ahead of the switch of standard output to binary, so a
  first-batch transfer now switches it as it is set up, as curl does.
- Left, filed: `%{num_connects}` 0 against curl's 1 (BL-6186); other at-once first-batch failures and the
  no-URL `-w` line ending off Windows (BL-6187).
- `touches` widened to `ParallelTransferAbort.cs`, `ParallelFirstBatch.cs`, `NoUrlTransfers.cs`, the abort
  timing tests (constructor change) and `Curl.Console/CLAUDE.md`; no other task in Doing named them.
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 100% line and branch, 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: cccfeddc 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. A -Z --fail-early transfer connecting when another fails is aborted as it connects and sends no request
