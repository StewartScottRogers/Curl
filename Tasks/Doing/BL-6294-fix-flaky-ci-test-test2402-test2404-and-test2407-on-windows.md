---
id: BL-6294
title: Fix flaky CI test test2402, test2404 and test2407 on Windows: HTTP/2 over HTTPS upstream cases hang past 20 seconds
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Http2.UnitLibrary, Curl.Http2.UnitTests]
requirement: none
created: 2026-12-03
completed:
---
# BL-6294 — Fix flaky CI test test2402, test2404 and test2407 on Windows: HTTP/2 over HTTPS upstream cases hang past 20 seconds

## Goal

Upstream cases test2402, test2404 and test2407 (HTTP/2 over HTTPS, several transfers) finish within the
ratchet's 20 seconds on every Windows CI run.

## Context

These cases fail on `windows-latest` in the fast tests with "test240x is on PassingUpstreamCases.txt
and now fails: curl did not finish within 20 seconds". The ratchet retries, so each failed case takes
about 80 seconds. They pass on Linux, on macOS, and on most Windows runs.

- CI run 47067440209, commit `6879ff2218` (2026-12-03): test2402 and test2404 failed.
- PR #455's run, 2026-12-02: test2402, test2404 and test2407 failed, and a rerun of the failed jobs passed.

A hang is the symptom, not a slow machine. Look at how Curl's HTTP/2 client ends several streams on one
TLS connection on Windows, for example:

- a final WINDOW_UPDATE or GOAWAY read that waits for bytes that never come;
- SslStream close_notify;
- the stand-in server's shutdown order.

Reproduce it locally with the manual runner in a loop:
`CURL_UPSTREAM_CASE=2402 dotnet test Curl.Conformance.UnitTests --filter "TestCategory=Manual"`, 30 or more
runs, and with `-v`/`--trace` in the case's command line if the harness allows. The fix may be in
`Curl.Http2.UnitLibrary`, `Curl.Networking.UnitLibrary` or the HTTP/2 stand-in in
`Curl.Conformance.UnitLibrary`. Refine `touches` once the cause is known.

## Acceptance criteria

- [ ] Notes name the cause of the hang, with the evidence: the trace, or the stack of the stuck task.
- [ ] Each of test2402, test2404 and test2407 passes 30 runs in a row through the manual runner on Windows.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the fix.
- [ ] `dotnet build` is clean, and the fast tests are green for every test project the change can affect. `Measure-CodeQuality.ps1 -Library <each changed library>` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: f448d689 3d6b0c07 2f8b0ec3 0d3bbb7e.
