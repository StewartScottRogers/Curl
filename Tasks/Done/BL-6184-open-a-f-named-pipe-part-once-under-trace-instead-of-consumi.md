---
id: BL-6184
title: Open a -F named pipe part once under --trace instead of consuming it while sizing form files
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6179]
touches: [Curl.Console/CurlCommandRunner.TraceFileOpening.cs, Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs, Curl.Core.UnitTests/Multipart, Curl.Console.UnitTests/CurlCommandRunnerFormTracePipeTests.cs, Curl.Console/CurlCommandRunner.Form.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console/CLAUDE.md, Curl.Core.UnitLibrary/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] A unit test in `Curl.Console.UnitTests` shows a `-F` file part that cannot be sought, under `--trace`, opened for reading once, its bytes sent.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The sizing open of a file that cannot be sought is now kept (by path, in part order) and handed to the form build
  through a new `takeFileOpenedBeforeTrace` parameter of `BuildAsync`/`BuildMailMessageAsync`; any build takes it,
  the `-Z` set-up build included, and one no build took is closed at the run's end (ADR-1522). Matches the `-T`
  handling of BL-6178; curl itself only `stat`s (read in `lib/mime.c`, not measured, no new output text).
- `touches` widened for `CurlCommandRunner.Form.cs` (passes the kept open), `CurlCommandRunner.OptionGroups.cs`
  (closes untaken opens) and the two project `CLAUDE.md` files; no other task in Doing named any of them.
- Verified: build 0 warnings, fast tests green, format clean on the changed files, `Measure-CodeQuality.ps1` on
  `Curl.Core.UnitLibrary` and `Curl.Console` 0 failing members. Tests use the in-memory file system, so they are
  platform-neutral; a real FIFO was not exercised.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: be354131 3d836d5e.
- 2026-11-29: Doing -> Done. A -F named pipe part under --trace is opened once and its writer's bytes are sent (ADR-1522).
