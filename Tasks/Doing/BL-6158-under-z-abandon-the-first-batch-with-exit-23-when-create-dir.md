---
id: BL-6158
title: Under -Z abandon the first batch with exit 23 when --create-dirs cannot make an -o directory
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelOutputDirectoryFailureTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6158 — Under -Z abandon the first batch with exit 23 when --create-dirs cannot make an -o directory

## Goal

Under `-Z`, an `-o` directory `--create-dirs` cannot make in a first-batch transfer ends the run as curl 8.22.0 does.

## Context

Measured by BL-6145 (2026-11-29, `/ucrt64/bin/curl.exe` 8.22.0, port 1 refusing, `f` an existing file):
`-Z -sS U/ok --next -sS --create-dirs -o f/x/y U/a` exits 23 under curl, with `curl: Error creating directory f/x`
and two `curl: (23)` lines; Curl starts the transfers and exits 7. The `-D` case is done: see
`HeaderFileSetupFailureAsync` in `Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs`. Measure the order of the
`-o`, `-D` and `-T` checks, and the `--libcurl` bytes, before pinning them.

## Acceptance criteria

- [ ] The repro gives the same exit code, stderr lines and `--libcurl` bytes as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: e71f7a59 6062d7e5 3d836d5e.
