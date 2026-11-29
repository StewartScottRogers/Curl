---
id: BL-6156
title: Under -Z, skip a first-batch transfer whose --etag-save file cannot be created before its -T or -F file is opened
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6156 — Under -Z, skip a first-batch transfer whose --etag-save file cannot be created before its -T or -F file is opened

## Goal

Under `-Z`, a transfer of the first batch skipped because its `--etag-save` file cannot be created ends as curl
8.22.0's does: its `-T` or `-F` file is not opened and nothing of it is reported or written to `--libcurl`.

## Context

Measured by BL-6143 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0:
- `-Z --libcurl lc.c --etag-compare noetag --etag-save nodir/x -T nofile http://127.0.0.1:1/a`: curl exits 0 after the
  two warnings and writes 489 bytes; Curl then prints `cannot open 'nofile'`, exits 26 and writes 1117 bytes.
- `-Z --libcurl lc.c --etag-save nodir/x http://127.0.0.1:1/a --next -T nofile http://127.0.0.1:1/b`: curl does not
  abandon on `/b`'s missing file at set-up: it performs and exits 7 (853-byte source, progress meter); Curl abandons the
  batch, exits 26 and writes 1264 bytes. Measure which transfer curl performs and what happens to the `--next` group.

`SetUpEtagFilesAndHoldInFirstBatchAsync` in `Curl.Console/CurlCommandRunner.EtagFiles.cs` sets the ETag files up
before `HoldInFirstBatchAsync` and keeps the outcome in `RunningTransferState.EtagFilesSetUpInFirstBatch`.

## Acceptance criteria

- [ ] Both repros end with curl 8.22.0's exit code, stderr and `--libcurl` bytes (connect times in messages aside).
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes


## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b5227925 6062d7e5 3d836d5e.
