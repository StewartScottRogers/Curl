---
id: BL-6858
title: Fix CI failure RunAsync_TelnetStalledAfterAReply_EndsAtMaxTimeWithCurlsTelnetMessage on Linux and macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerMaxTimeTests.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6858 — Fix CI failure RunAsync_TelnetStalledAfterAReply_EndsAtMaxTimeWithCurlsTelnetMessage on Linux and macOS

## Goal

The Console max-time telnet test passes on Windows, Linux and macOS.

## Context

CI run 50003159974 failed on Linux and macOS: the test expected 'Timeout was reached' (BL-6848) but got 'Time-out'. The runner gives telnet an empty seekable MemoryStream as standard input, which the handler reads as a sized upload read to its end (curl 8.24.0 keeps Time-out then); real standard input is not seekable. Whether the loop has polled the empty read before -m passes is timing-dependent.

## Acceptance criteria

- [x] The test gives telnet an unseekable empty standard input and passes on every platform.
- [x] `dotnet build` is clean and the Console and Telnet fast tests are green.

## Notes

curl 8.24.0 behaves the same on every platform: lib/telnet.c's poll loop (is_fread_set, 100 ms) and the WinSock loop both call the tool's read callback, which src/tool_cb_rea.c aborts once -m has passed (on Unix after waiting on fd 0 up to -m), then the loop reports Time-out and the tool replaces the text with Timeout was reached. It returns 0 first only for a sized upload (-T file) read to its end. The product is right; the Console test fed an empty seekable MemoryStream as standard input, which the handler treats as a sized upload, so the outcome depended on whether the loop had polled the empty read before the clock moved (Windows did not, Linux and macOS did). The test now passes an unseekable empty stream. Known imprecision left: real standard input redirected from a regular file (no -T) is seekable and would also read as sized, whereas curl's uploadfilesize is -1 there.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: b8ce6f5b e6b5de98.
- 2026-12-17: Doing -> Done. test feeds telnet unseekable standard input
