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
completed:
---
# BL-6810 — --etag-save writes to a named pipe or device and exits 0, as curl 8.24.0

## Goal

`--etag-save` to a named pipe or device (`\\.\pipe\x` on Windows, a FIFO elsewhere) writes the ETag and exits 0, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `tool: defer etag-save write until transfer completes [365]` (BL-6776) writes the saved ETag after the transfer. Measured 2026-12-16: a server answering `ETag: "abc"` with `--etag-save \\.\pipe\l2etag` read by a named pipe server: curl 8.24.0 exits 0 and the pipe receives `"abc"` plus a newline; Curl prints `curl: Failed writing etag` and exits 23 with nothing received. `--etag-save NUL` exits 0 in both. BL-6776 kept the old failure for special files. See `CurlCommandRunner.EtagFiles.cs`.

## Acceptance criteria

- [ ] The probe above exits 0 and delivers the line to the pipe.
- [ ] NUL, a regular file and `-` are unchanged.
- [ ] A focused unit test in Curl.Console.UnitTests uses a stand-in file system.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
