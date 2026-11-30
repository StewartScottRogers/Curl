---
id: BL-6156
title: Under -Z, skip a first-batch transfer whose --etag-save file cannot be created before its -T or -F file is opened
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console/CurlCommandRunner.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelEtagSaveSkipTests.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] Both repros end with curl 8.22.0's exit code, stderr and `--libcurl` bytes (connect times in messages aside).
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 (Windows, `/ucrt64/bin/curl.exe` 8.22.0): BL-6144 (committed after BL-6143's measurement)
  already stopped the `-T`/`-F` file being opened, and repro 2 already matched (exit 7, the same 853 `--libcurl`
  bytes; the transfer performed is `/a`, with the `--next` group's options, and `/b` is never set up).
- What was left in repro 1: a `-Z` run of nothing but skipped transfers exits 0 in curl with no
  `curl: no transfer performed`; Curl printed it and exited 26. Only curl's serial loop reports it, so
  `TransferGroupsAndEndRunAsync` now calls `ReportNoTransferPerformedAsync` for a run without `-Z` alone. The old
  test expecting 26 under `-Z` was not measured and now expects 0.
- After the fix both repros give curl's exit code, stderr (connect times aside) and `--libcurl` bytes (hashes
  equal). `-F`, `-D`, `--create-dirs` and several-group cases measured the same too. No ADR: it matches measured
  curl.
- One other difference found, filed as BL-6166 (a late transfer's warning order past the first batch).
- `touches` widened: neither `CurlCommandRunnerParallelFirstBatch.cs` nor `EtagFiles.cs` needed a change; the fix
  is in `OptionGroups.cs`, with doc comments in `CurlCommandRunner.cs`, `Curl.Console/CLAUDE.md` and the old test
  in `CurlCommandRunnerEtagTests.cs`. No task in Doing on `origin/work/dark-factory` names any of them.
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members.


## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b5227925 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. a -Z run of nothing but --etag-save skips exits 0 with no 'no transfer performed', so both repros match curl 8.22.0
