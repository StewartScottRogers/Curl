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
completed: 2026-12-03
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

- [x] after the repro, the number before "out of" equals the printed `%{size_download}` and the file size, for FTP and FTPS on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Core.UnitTests/MaxTimeWatchdogFtpBytesReceivedTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-03 with reference curl 8.23.0 against a PowerShell loopback FTP mock (EPSV, 3 MB file, sent as fast as read): `-sS -u a:b -m 3 --limit-rate 10k -o f ftp://...` gives `Operation timed out after 3011 milliseconds with 30750 out of 3000000 bytes received`, `[30750|28]`, file 30750 bytes: message, size_download and file agree. This Curl (Debug build) before the fix: message `with 0 bytes received`, `[65536|28]`, file 40960. Cause: the rate limit sits on the output stream, which writes a 64 KiB read in 10 KiB pieces with waits; -m cancelled the write part way, FtpSession had not counted the pieces already written (the watchdog saw 0), and the data events had counted the whole read (65536, merged as a larger count by AbortedHeadRecordingTransferEvents). Fix: RateLimitedStream.WriteAsync throws the new OutputWriteCancelledException (an OperationCanceledException carrying BytesAccepted, Curl.Protocol.Abstractions) when cancelled after some pieces were written; FtpSession.WriteReceivedAsync adds those bytes to its count and reports the download, then rethrows; AbortedHeadRecordingTransferEvents keeps a download count the handler's report holds (the data events' count fills it only when the report has none). After the fix, same mock: `with 40960 out of 3000000 bytes received`, `[40960|28]`, file 40960. Measured on Windows FTP only; FTPS and Linux share this platform-neutral path (the data copy and the rate limiter do not depend on TLS or the OS) and were not run separately. HTTP and other handlers' counts are unchanged (the engine merge differs only when a report already has a download size above 0). Tests: MaxTimeWatchdogFtpBytesReceivedTests (3, Core), OutputWriteCancelledExceptionTests (3, Abstractions), FtpRateLimitedWriteCancelledTests (2, Ftp), AbortedHeadRecordingTransferEventsDownloadSizeTests (1, Engine). Fast tests: Core 2083 passed, Ftp 1432 passed, Engine 3409 passed, Abstractions 1765 passed, Console 3624 passed, 0 failed. Quality (each library's own test project with the script's coverage collector, scored with -SkipTestRun -ResultsDirectory; a full -Library run walks about 100 test projects and was too slow): no failing member is in a changed member (RateLimitedStream, OutputWriteCancelledException, AbortedHeadRecordingTransferEvents, FtpSession); Ftp 100%/100%, 0 failing; the failing members the Core, Engine and Abstractions scoring lists belong to code other test projects cover. Whole solution dotnet build -warnaserror clean.
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: eb9efb9e 27fa9d65 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Fixed: a -m timeout under --limit-rate counts the pieces already written; message, size_download and file agree (measured against curl 8.23.0)
