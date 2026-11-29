---
id: BL-6145
title: Under -Z a -D file that cannot be opened in a later first-batch transfer abandons the batch with exit 23 in curl; Curl starts the transfers
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelHeaderFileFailureTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6145 — Under -Z a -D file that cannot be opened in a later first-batch transfer abandons the batch with exit 23 in curl; Curl starts the transfers

## Goal

Under `-Z`, a `-D` file that cannot be opened in a first-batch transfer after the first ends the run as curl 8.22.0
does.

## Context

Measured by BL-6133 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0, port 1 refusing:
`-Z -sS U/ok --next -sS -D nodir/h U/a` exits 23 under curl and 7 under Curl, and
`-Z -sS U/ok -D nodir/h --next -sS -T nofile U/a` exits 23 under curl and 26 under Curl. The `--libcurl`
bytes already match. See `HoldInFirstBatchAsync` in `Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs`.

## Acceptance criteria

- [ ] Both repros give the same exit code and stderr lines as curl 8.22.0 (connect times aside).
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: fda47cec 6062d7e5 3d836d5e.
