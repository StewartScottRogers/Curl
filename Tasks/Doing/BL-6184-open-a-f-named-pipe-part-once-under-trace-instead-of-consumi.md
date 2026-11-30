---
id: BL-6184
title: Open a -F named pipe part once under --trace instead of consuming it while sizing form files
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6179]
touches: [Curl.Console/CurlCommandRunner.TraceFileOpening.cs, Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs, Curl.Core.UnitTests/Multipart, Curl.Console.UnitTests/CurlCommandRunnerFormTracePipeTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6184 — Open a -F named pipe part once under --trace instead of consuming it while sizing form files

## Goal

Under `--trace` or `--trace-ascii`, a `-F` part naming a named pipe sends what its writer sends, with or without `-Z`.

## Context

Found in BL-6179 (2026-11-29), read from the code, not measured. `SizeFormFilesBeforeTraceFileOpensAsync`
(`CurlCommandRunner.TraceFileOpening.cs`) opens and closes every `-F` file part before the trace file opens; for a FIFO
off Windows the close ends its writer and the build waits for another. curl 8.22.0's `curl_mime_filedata` only calls
`stat`. See BL-6178 (the same for `-T`) and ADR-1521.

## Acceptance criteria

- [ ] A unit test in `Curl.Console.UnitTests` shows a `-F` file part that cannot be sought, under `--trace`, opened for reading once, its bytes sent.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: be354131 3d836d5e.
