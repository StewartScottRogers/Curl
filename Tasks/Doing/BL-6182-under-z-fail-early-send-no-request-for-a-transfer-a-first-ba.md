---
id: BL-6182
title: Under -Z --fail-early, send no request for a transfer a first-batch failure aborts before it connects
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Console/ParallelRun.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] The command line above gives the same requests, stdout, stderr and exit code as curl 8.22.0 with a 200 ms answer.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: cccfeddc 6062d7e5 3d836d5e.
