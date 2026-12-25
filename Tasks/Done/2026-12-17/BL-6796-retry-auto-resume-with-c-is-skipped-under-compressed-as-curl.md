---
id: BL-6796
title: --retry auto-resume with -C - is skipped under --compressed, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.ResumeRange.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6796 — --retry auto-resume with -C - is skipped under --compressed, as curl 8.24.0

## Goal

`-C - --retry N --retry-all-errors --compressed` does not auto-resume a partly received file: the retry sends no Range header and truncates the file, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `tool_operate: do not auto-resume compressed transfers [323]`: `is_outfile_auto_resumable` now requires `!config->encoding`. Measured 2026-12-16 with `Record-CurlExchange.ps1` (first answer 200 with `Accept-Ranges: bytes`, `Content-Length: 10` and 4 body bytes then close; second answer 206 `bytes 4-9/10`): without `--compressed` both curl 8.24.0 and Curl send `Range: bytes=4-` on the retry and the file ends `abcd456789`; with `--compressed` curl 8.24.0 sends two identical requests with no Range header (each with `Accept-Encoding: deflate, gzip, br, zstd`) and the file holds only `456789`; Curl still sends `Range: bytes=4-` and keeps `abcd`. Start in `CurlCommandRunner.ResumeRange.cs` and `RetryPolicyMapping.cs`.

## Acceptance criteria

- [x] With `--compressed` a retry after a partial download sends no Range header and truncates the output file, bytes as measured above.
- [x] Without `--compressed` the retry still resumes (unchanged).
- [x] A focused unit test in Curl.Console.UnitTests pins both.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

IsAutoResumable in CurlCommandRunner.Retry.cs now requires !options.Compressed (curl 8.24.0 is_outfile_auto_resumable). Measured from Curl.Console.UnitTests only.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 887acdf9 e8dba533 cccaa543 5f6ca825.
- 2026-12-16: Doing -> Done. A retry under --compressed no longer auto-resumes with -C -, as curl 8.24.0
