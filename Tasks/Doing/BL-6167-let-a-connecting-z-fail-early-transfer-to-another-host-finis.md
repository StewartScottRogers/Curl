---
id: BL-6167
title: Let a connecting -Z --fail-early transfer to another host finish past the abort delay, as curl reports it
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] The command line above gives the same exit codes per `%{urlnum}` as curl 8.22.0.
- [ ] Focused unit tests in `Curl.Console.UnitTests` pin the behaviour, and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 6bdf396e eba82372.
