---
id: BL-6158
title: Under -Z abandon the first batch with exit 23 when --create-dirs cannot make an -o directory
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelFatalSetup.cs, Curl.Console/RunningTransferState.cs, Curl.Console/UrlTransfer.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelOutputDirectoryFailureTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] The repro gives the same exit code, stderr lines and `--libcurl` bytes as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Plan: in `HoldInFirstBatchAsync`, make the output file's `--create-dirs` directories after the `-D` check and
  before the `-T` and `-F` checks; a failure abandons the batch, and the failing transfer has its own report.
- Added to `touches`: `ParallelFatalSetup.cs`, `RunningTransferState.cs`, `UrlTransfer.cs` and `Curl.Console/CLAUDE.md`.
  None is named by another task in Doing on `origin/work/dark-factory`. `ParallelSkippedTransfers.cs` and
  `WriteOut.cs` (held by BL-6163) were not changed: the failing transfer reports through its own method.
- Measured on `/ucrt64/bin/curl.exe` 8.22.0 (2026-11-29, port 1 refusing, `f` an existing file): order is `-D`,
  output directory, then `-T`/`-F`; the failing transfer prints `%{xfer_id}` and `%{conn_id}` -1, `%{url}` as
  given and empty `%{url_effective}`, `%{filename_effective}` and `%{scheme}`; held transfers keep their number;
  no `-c`, `--hsts` or `--alt-svc` file is written; a failing extra transfer starts none; `--libcurl` holds nothing of
  the failing one. Curl gave the same exit code and stderr on all 15 cases, and the same `--libcurl` file hashes
  (`719DEAACBA89A74C` with an earlier transfer, `956A60BA3F99C752` when the failing one is first).
- Not in scope and not copied: when the failing transfer is past the first batch (`--parallel-max 1`, two URLs, then
  the failing one) curl 8.22.0 loops, printing `Error creating directory f/x` and `curl: (3) No URL set` with a
  rising `%{xfer_id}` until killed (4.6 MB of output in 15 s). Curl does not loop, which is the better behaviour;
  no task filed.
- Gates: `dotnet build` clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Console` 0 failing members.
  The new tests use an in-memory file system, so they do not depend on the platform.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: e71f7a59 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z a --create-dirs output directory that cannot be made in the first batch abandons it with exit 23, as curl 8.22.0 does.
