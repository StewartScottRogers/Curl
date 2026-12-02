---
id: BL-6179
title: Under -Z do not consume a first-batch -F named pipe part while setting the batch up
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6173]
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.Form.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelUploadPipeTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6179 — Under -Z do not consume a first-batch -F named pipe part while setting the batch up

## Goal

Under `-Z`, a first-batch `-F` part naming a named pipe sends what its writer sends, the pipe not consumed by the batch set-up.

## Context

Found in BL-6173 (2026-11-29), reasoned from the code, not measured (lanes run on Windows).
`FormSetupFailureAsync` (`CurlCommandRunner.ParallelFirstBatch.cs`) builds the form, which opens each file part
(`MultipartFormBodyBuilder`), and disposes it; the transfer builds it again. For a FIFO off Windows the close ends its
writer and the second open waits for another. Measure or read what curl 8.22.0's `curl_mime_filedata` opens at set-up.

## Acceptance criteria

- [x] A unit test in `Curl.Console.UnitTests` shows a first-batch `-F` file part that cannot be sought opened for reading once, its bytes sent.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- `touches` widened with `CurlCommandRunner.Form.cs` (the sending build takes the kept body) and `Curl.Console/CLAUDE.md` (describes the set-up); no task in Doing names either.
- curl 8.22.0 read, not measured (a FIFO needs Linux or macOS): `curl_mime_filedata` only stats the file, and opens it to send.
- Chose to keep the unseekable set-up body for the transfer that sends it (ADR-1521), as BL-6173 does for `-T`.
- Tests: `Curl.Console.UnitTests` 3530 passed, 38 skipped; `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members. Platform-neutral: in-memory files only.
- The `--trace` form sizing still consumes a pipe part: filed as BL-6184.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 2c12e4fd 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z a first-batch -F named pipe part is opened once at set-up and its bytes sent
