---
id: BL-7710
title: Write the --trace-config timer expires-in pair after the first pollset round, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7710 — Write the --trace-config timer expires-in pair after the first pollset round, as curl 8.24.0 does

## Goal

The first [TIMER] [CONNECTTIMEOUT] expires in and gives multi timeout pair is written where curl writes it.

## Context

Second half of STD-564 in BL-7707. Measured on curl 8.24.0 for Windows: the pair follows the first adjust_pollset lines; Curl writes it before them.

## Acceptance criteria

- [x] A unit test pins the order measured from curl 8.24.0 under --trace-config network.

## Notes

Commit 3204903324. Measured with curl 8.24.0 on Windows, `--trace-config network` with and without `--connect-timeout` and `-m`, one address, two families, and a refused port: after the socket opens come the DNS lines, `adjust_pollset`, `[MULTI] pollset`, the `expires in` lines, `gives multi timeout`, then `multi_wait`.

Writing the round as the socket opens, the first suggestion, put it before the DNS lines. Instead each wait is written as it ends, so the timer lines of a connect that hangs appear when it ends. `MultiStateTraceEvents` now puts its two lines around the timers. Tests: `ConnectWaitTraceOrderTests`, `MultiStateTraceEventsTests`. Not changed: a second address tried after a refusal still writes no timer lines, where curl repeats them.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 830279a3.
- 2027-01-01: Doing -> Done. CI run 53235487176 passed
