---
id: BL-6226
title: Fix fitness finding STD-266: FTP/FTPS: a -m timeout under --limit-rate reports far fewer bytes in the error message than were received and written
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary/MaxTimeWatchdog.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Core.UnitTests/MaxTimeWatchdogFtpBytesReceivedTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6226 — Fix fitness finding STD-266: FTP/FTPS: a -m timeout under --limit-rate reports far fewer bytes in the error message than were received and written

## Goal

STD-266 from the outside fitness review of 2026-12-02T1448 no longer reproduces: FTP/FTPS: a -m timeout under --limit-rate reports far fewer bytes in the error message than were received and written. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows FTP 4 runs, FTPS 1; Linux FTP 1) · **Area:** FTP/FTPS timeout message, both platforms. HTTP is correct.
- **Server:** `docker run -d --name vsftpd -p 127.0.0.1:45021:21 -p 127.0.0.1:45100-45109:45100-45109 -e PASV_MIN=45100 -e PASV_MAX=45109 -e FTPS=off curlreview/vsftpd:1` with a 300000-byte `/home/test/big.bin` (user `test`/`test`). FTPS: the same with `-e FTPS=required`, and `-k --ssl-reqd` on the command line.
- **Repro:** `curl -sS -u test:test -m 2 --limit-rate 50k -o x.bin -w "[%{size_download}|%{exitcode}]" ftp://127.0.0.1:45021/big.bin; stat -c %s x.bin`
- **Expected (REF1 8.22):** e.g. `curl: (28) Operation timed out after 2008 milliseconds with 118784 out of 300000 bytes received`, `[118784|28]`, file 118784 bytes: the count in the message equals `size_download` and the file size.
- **Actual (.NET):** Windows: `… with 14480 out of 300000 bytes received`, `[116880|28]`, file 116880 bytes (another run: 32768 vs 135168). FTPS: 98304 vs 114688. Linux: 57344 vs 147936.
- **Likely location:** `Curl.Core.UnitLibrary/MaxTimeWatchdog.cs` (~line 193) builds the message from `bytesReceived`, which the FTP data path does not keep up to date under rate limiting (unlike `HttpTransferMessages`).
- **Acceptance check:** after the repro, the number before "out of" equals the printed `%{size_download}` and the file size, for FTP and FTPS on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] after the repro, the number before "out of" equals the printed `%{size_download}` and the file size, for FTP and FTPS on Windows and Linux.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Core.UnitTests/MaxTimeWatchdogFtpBytesReceivedTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: eb9efb9e 27fa9d65 06ae493a efc6e1b7.
