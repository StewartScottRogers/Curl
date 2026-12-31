---
id: BL-7634
title: Give %{http_code} 000 when an FTP data connection's CONNECT reply stalls until the time limit
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7634 — Give %{http_code} 000 when an FTP data connection's CONNECT reply stalls until the time limit

## Goal

When a proxy's 200 reply to an FTP data connection's CONNECT stalls until the time limit, `%{http_code}` is curl 8.24.0's 000.

## Context

Measured in BL-7606 (curl 8.24.0, Windows and Linux, `-p -m 2`, proxy answering the data CONNECT with all or part of `HTTP/1.1 200 OK` and then nothing): curl gives `%{http_code}` 000, Curl 229, the control connection's EPSV code. Counts and `%{http_connect}` match. BL-7599 measured a stalled 403, where `%{http_code}` matched. Read only: start at ADR-2037 and `AbortedHeadRecordingTransferEvents`.

## Acceptance criteria

- [x] `%{http_code}` matches curl 8.24.0 for a stalled 200 and a stalled 403 data CONNECT, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced on Windows against curl 8.24.0 (`-p -m 2`, data CONNECT unanswered, a partial or unfinished 200, an unfinished 403): curl 000, Curl 229, the 403 too (BL-7599's matching 403 was ended by `--connect-timeout`).
- Cause: `FtpSession` zeroed the code only when the dial returned, and `-m` cancels out of it. It now zeroes it as the CONNECT is asked. Curl's values then matched curl's for the four cases, a tunnel opened with `TYPE` unanswered and `--connect-timeout`.
- `FtpProtocolHandlerProxyDataRefusalReportTests` pins it (`-m` cancels for any reply, so one test covers the 200 and the 403, which only the connector reads). ADR-2037 amended; ADR 2047 not used.
- Ftp.UnitTests 1593 passed, 9 skipped; Console.UnitTests 4406 passed, 44 skipped; Ftp gates 0 failing. Not measured on Linux.
- Committed as `fix(ftp): BL-7634 ...`. The stderr difference under `--connect-timeout` is BL-7635.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 457f57c3 c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
