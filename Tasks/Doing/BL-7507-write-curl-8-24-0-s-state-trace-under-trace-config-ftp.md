---
id: BL-7507
title: Write curl 8.24.0's state trace under --trace-config ftp
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpStateTrace.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FtpProtocolHandlerStateTraceTests.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7507 — Write curl 8.24.0's state trace under --trace-config ftp

## Goal

Under `--trace-config ftp`, Curl writes the state trace curl 8.24.0 writes.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7215 (`Record-CurlExchange.ps1 -Ftp`, curl 8.24.0 official Windows build). The trace is
still that of curl 8.21 to 8.23. curl 8.24.0 writes `[FTP] setup connection -> 0` without `[STOP]`, leaves out `ftp_domore_pollset()`
and `closing DATA connection` in most runs, adds `[FTP] recv(len=102400) -> 0, n` lines, writes `[FTP] FTP ended with bad error code`
after a `--max-filesize` stop, writes no `[PASS] done, result=67` line when the login fails, and goes through other states for `-I`
(`[TYPE]`, `[SIZE]`, `[REST]`, `[RETR_PREQUOTE]`) and for a reused connection (`[RETR_TYPE]`). About 190 test lines pin the old trace.

## Acceptance criteria

- [ ] A download, an upload, `-I`, a listing, a quote, a reused connection, an active transfer and a failed login, each measured with curl 8.24.0, give the same trace.
- [ ] The tests in `FtpProtocolHandlerStateTraceTests` pin the new trace.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 22a10a9e f7a75e5c 722cb6df c271975f efc6e1b7.
