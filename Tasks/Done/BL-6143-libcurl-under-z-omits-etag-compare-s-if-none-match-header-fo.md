---
id: BL-6143
title: --libcurl under -Z omits --etag-compare's If-None-Match header for a transfer of an abandoned first batch
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/RunningTransferState.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6143 — --libcurl under -Z omits --etag-compare's If-None-Match header for a transfer of an abandoned first batch

## Goal

Under `-Z` with `--etag-compare`, the `--libcurl` source after an abandoned first batch is byte-identical to curl
8.22.0's.

## Context

Measured by BL-6133 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0:
`-Z -sS --libcurl lc.c --etag-compare noetag -T nofile http://127.0.0.1:1/a` writes 1168 bytes, with the
`If-None-Match` header list; Curl writes 951, without it. `RecordAbandonedLibcurlTransferAsync` in
`Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs` sets no `IfNoneMatchHeaders`; `PrepareEtagFilesAsync` shows how a performed
transfer gets them (watch for its warning lines, which curl may print here too).

## Acceptance criteria

- [x] The repro writes the same `--libcurl` bytes and stderr as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 with `/ucrt64/bin/curl.exe` 8.22.0: curl sets up `--etag-compare` (warning included) for every
  transfer of the first batch before any `cannot open` line or form error, for `-T` and `-F` failures alike, and the
  headers pile up per group as in a serial run.
- Fix: `SetUpEtagFilesAndHoldInFirstBatchAsync` sets both ETag files up as a transfer is held (so a performed first
  batch also warns during set-up, once per transfer), `PrepareEtagFilesAsync` reuses that outcome, and
  `RecordAbandonedLibcurlTransferAsync` carries the `If-None-Match` lines. `--etag-save` is set up there too, so
  compare and save naming one file still see each other in order. No ADR: it only matches curl.
- `touches` widened to `CurlCommandRunner.ParallelStart.cs` (the hook; `ParallelFirstBatch.cs` is BL-6145's),
  `RunningTransferState.cs` and `Curl.Console/CLAUDE.md`; no task in Doing named them.
- Compared with curl afterwards: the repro and its `-F`, glob, `-T` glob, `--next` and serial variants are identical
  (exit code, stderr, source). A `--etag-save` skip in the first batch still differs, as before: filed as BL-6153.
- Gates: build clean (0 warnings), fast tests green (all 115 test assemblies passed),
  `Measure-CodeQuality.ps1 -Library Curl.Console` 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9182b53a 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. under -Z, --libcurl carries --etag-compare's If-None-Match header for an abandoned first batch, as curl 8.22.0
