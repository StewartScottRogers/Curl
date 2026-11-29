---
id: BL-6145
title: Under -Z a -D file that cannot be opened in a later first-batch transfer abandons the batch with exit 23 in curl; Curl starts the transfers
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelHeaderFileFailureTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] Both repros give the same exit code and stderr lines as curl 8.22.0 (connect times aside).
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 with `/ucrt64/bin/curl.exe` 8.22.0: a `-D` file (or its `--create-dirs` directory) that cannot
  be opened in any first-batch transfer, the first included, abandons the batch: `curl: Failed to open <file>`, one
  `curl: (23)` line for each transfer set up so far, nothing starts, exit 23, and nothing after it is set up. It is
  checked before `-T`. Unlike a `-T` failure, one in the batch's extra transfer starts none of the others.
- Fix: `HoldInFirstBatchAsync` opens the `-D` file first (`HeaderFileSetupFailureAsync`), through
  `OpenHeaderFileAsync`, split out of `TransferWithHeaderFileAsync`; the failing transfer is left out of the
  `--libcurl` source. No ADR: it only matches curl.
- Compared byte for byte with curl afterwards (stderr, stdout, exit code, `--libcurl` file): both repros, with and
  without `--libcurl`, `-F`, `--create-dirs -D` under `-Z` and serial: all the same. The `-c` jar the held transfers
  wrote before is no longer written, as curl writes none.
- touches: added `CurlCommandRunner.HeaderOutput.cs` (the shared open), `CurlCommandRunner.ParallelSkippedTransfers.cs`
  (the `--libcurl` entry) and `Curl.Console/CLAUDE.md`; no task in Doing on `origin/work/dark-factory` names them.
- Follow-ups filed: BL-6157 (`-w` values), BL-6158 (`--create-dirs -o` under `-Z`), BL-6159 (`-D` named pipe). The
  shift may renumber them, as the shared branch already holds those IDs.
- curl 8.22.0 loops, printing `Failed to open` and `(3) No URL set` without end, when the failing `-D` transfer is
  past the first batch (`--parallel-max 1 U/1 U/2 U/3 --next -D nodir/h U/4`); curl's defect, nothing to copy.
- Seen once, not chased: `-Z --parallel-max 1 U/1 --next -T nofile U/2` printed `U/1`'s `(7)` line before
  `cannot open` under curl and after it under Curl (both exit 26).
- Gates: build clean, fast tests green, `Measure-CodeQuality.ps1 -Library Curl.Console` 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: fda47cec 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. under -Z a first-batch -D file that cannot be opened abandons the batch with exit 23, as curl 8.22.0 does
