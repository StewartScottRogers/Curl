---
id: BL-6180
title: Under -Z --fail-early, run a first-batch transfer that an at-once failure keeps from starting, as curl runs it
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyFirstBatchTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] A transfer within `--parallel-max` in the first batch, not yet started when an earlier one fails under `--fail-early`, is aborted with 42 or ends with its own connect result, as curl 8.22.0 reports it, pinned by a unit test with a first transfer that fails synchronously.
- [ ] The fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: e47391a5 385a9d14.
