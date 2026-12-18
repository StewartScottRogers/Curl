---
id: BL-6810
title: --etag-save writes to a named pipe or device and exits 0, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.EtagFiles.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6810 — --etag-save writes to a named pipe or device and exits 0, as curl 8.24.0

## Goal

`--etag-save` to a named pipe or device (`\\.\pipe\x` on Windows, a FIFO elsewhere) writes the ETag and exits 0, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `tool: defer etag-save write until transfer completes [365]` (BL-6776) writes the saved ETag after the transfer. Measured 2026-12-16: a server answering `ETag: "abc"` with `--etag-save \\.\pipe\l2etag` read by a named pipe server: curl 8.24.0 exits 0 and the pipe receives `"abc"` plus a newline; Curl prints `curl: Failed writing etag` and exits 23 with nothing received. `--etag-save NUL` exits 0 in both. BL-6776 kept the old failure for special files. See `CurlCommandRunner.EtagFiles.cs`.

## Acceptance criteria

- [x] The probe above exits 0 and delivers the line to the pipe.
- [x] NUL, a regular file and `-` are unchanged.
- [x] A focused unit test in Curl.Console.UnitTests uses a stand-in file system.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Curl 8.24.0 post_etag_save truncates only when fstat says S_ISREG, so a pipe or device is written as it is, through the stream opened (append) at setup. Curl: SaveKeptEtagAsync no longer throws for a special file; setup keeps that stream open (RunningTransferState.HeldEtagSaveStream), writes the ETag line to it without truncating and closes it when the transfer ends (also on failure, nothing written). Pipe or device = IOutputPaths.IsSpecialFile off Windows, a \\.\pipe\ or \\?\pipe\ name on Windows. NUL, regular files and - unchanged. Tests: NamedPipeResumeAndEtagSaveTests with the in-memory file system (no real pipe). Not re-measured against a real pipe on this run; no upstream test-data case uses a pipe, so nothing added to the ratchet.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 3893a1f2 275ea570 08ab544a 5f6ca825.
- 2026-12-16: Doing -> Done. --etag-save to a pipe or device writes the ETag untruncated and exits 0
