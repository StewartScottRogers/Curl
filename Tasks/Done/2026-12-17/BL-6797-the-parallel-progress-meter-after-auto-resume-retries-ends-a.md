---
id: BL-6797
title: The parallel progress meter after auto-resume retries ends at 100 -- 26 0, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ParallelTransferProgress.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6797 — The parallel progress meter after auto-resume retries ends at 100 -- 26 0, as curl 8.24.0

## Goal

In parallel mode after retries that kept partial data (`--continue-at - --retry N --retry-all-errors`), the final progress line counts the whole file: `100 -- 26 0` for upstream case 3040.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `tool_progress: count retried transfers once [144]`; case 3040 is skipped by the harness (perl filter). Measured 2026-12-16 replaying case 3040 (five answers: 5 bytes of 26, 206 with 6 bytes, 404, 200 without Range, 206 with 15 bytes) with `--parallel --stderr f --continue-at - --retry 4 --retry-delay 1 --retry-all-errors -o out URL`: curl 8.24.0 and Curl send the same four Range requests and write the same file `abcdefghijklmnopqrstuvwxyz`; curl 8.24.0 ends the progress meter with `100 -- 26 0 ...` (percent, percent, total, uploaded columns), Curl ends with ` 57 -- 15 0 ...`. The retried-upload case 3039 already ends `100 100 10 6` in Curl. See `ParallelTransferProgress.cs` and `ParallelProgressMeter.cs`.

## Acceptance criteria

- [x] The last progress line of the replay above reads `100 -- 26 0` in its first four columns.
- [x] Case 3039 still ends `100 100 10 6`.
- [x] A focused unit test in Curl.Engine.UnitTests pins the retained-bytes accounting.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

ParallelTransferProgress keeps curl's dlretry (RetainedDownloaded) and ResetForRetry (progress_reset_retry) is called from the retry callback in CurlCommandRunner.Retry.cs with the bytes kept for resume; Downloaded = attempt + retained. Case 3040 stays skipped by the harness (perl filter), so no ratchet line. Unit tests: ParallelProgressMeterTests (Engine) and CurlCommandRunnerParallelRetryProgressMeterTests (Console).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: fc52c898 59957342 0aa97a60 5f6ca825.
- 2026-12-16: Doing -> Done. A -Z meter after resumed retries counts the whole file once (100 -- 26 0)
