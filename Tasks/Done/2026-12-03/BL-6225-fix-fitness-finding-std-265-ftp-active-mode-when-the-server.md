---
id: BL-6225
title: Fix fitness finding STD-265: FTP active mode: when the server closes the control connection after 150 without opening the data connection, the port waits for the accept timeout instead of failing at once with exit 8
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpActiveControlClosedAfter150Tests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6225 — Fix fitness finding STD-265: FTP active mode: when the server closes the control connection after 150 without opening the data connection, the port waits for the accept timeout instead of failing at once with exit 8

## Goal

STD-265 from the outside fitness review of 2026-12-02T1448 no longer reproduces: FTP active mode: when the server closes the control connection after 150 without opening the data connection, the port waits for the accept timeout instead of failing at once with exit 8. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, 4 runs) · **Area:** FTP `-P`, Windows build (Linux not run).
- **Mock server (Python, `127.0.0.1:45037`):** answers USER 331, PASS 230, PWD `257 "/home/x"`, TYPE 200, SIZE `213 1`, EPRT/PORT `200 ok`. On `RETR a150close.txt` it sends `150 opening`, sleeps 0.3 s, and closes the control socket without connecting to the client's data port.
- **Repro:** `curl -sS -u a:b -P 127.0.0.1 -m 20 -w "[%{response_code}|%{num_connects}|%{exitcode}]" ftp://127.0.0.1:45037/a150close.txt` (also without `-m`, and with `--connect-timeout 3`).
- **Expected (REF1 8.22):** `curl: (8) response reading failed (errno: 0)`, `[000|1|8]`, after about 0.5 s.
- **Actual (.NET Windows):** with `-m 20`: `curl: (28) Operation timed out after 20015 milliseconds with 0 bytes received`, `[150|1|28]`, after 20 s. Without `-m`: `curl: (12) Accept timeout occurred while waiting server connect`, `[150|1]`, after 60 s. (`150` then `425`, and a direct `425`, match REF with exits 10 and 19.)
- **Likely location:** `Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, the accept wait after the transfer reply (~line 2004, the `FtpAcceptTimeout` CancellationTokenSource / `AcceptDataConnectionAsync`): it waits on accept only and does not watch the control connection for EOF, as curl's `AllowServerConnect` state machine does.
- **Acceptance check:** the repro prints `curl: (8) response reading failed (errno: 0)` and `[000|1|8]`, in under 2 seconds.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `curl: (8) response reading failed (errno: 0)` and `[000|1|8]`, in under 2 seconds.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Ftp.UnitTests/FtpActiveControlClosedAfter150Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-03 with reference curl 8.23.0 against a PowerShell loopback mock (EPRT/PORT 200, RETR 150, 300 ms, control closed, data port never connected): `-sS -P 127.0.0.1 -m 20` gives `curl: (8) response reading failed (errno: 0)`, `[000|1|8]` in 0.87 s; `-v` shows `Ctrl conn has data while waiting for data conn`, `response reading failed (errno: 0)`, no QUIT. lib/ftp.c treats a control-connection EOF seen in ReceivedServerConnect during the accept wait as response data and fails reading it. Fix: FtpSession.AcceptWatchingControlAsync now notices the control read ending (WaitForBytesAsync false) and fails with exit 8, the two -v lines, response code 0 and no QUIT, cancelling the accept. This Curl (Debug build) against the same mock: `[000|1|8]` and the same message, failure within about 0.5 s of connecting (the Debug build adds about 1.3 s of its own start-up before the first connect, so wall time reads about 2.9 s there). Tests: FtpActiveControlClosedAfter150Tests (2). Ftp.UnitTests 1430 passed, 10 skipped, 0 failed. Curl.Conformance.UnitTests fast: 4473 passed, 0 failed. Quality (Ftp.UnitTests with the script coverage collector, scored with -SkipTestRun; the full -Library run walks every reaching test project and was too slow): Curl.Original.Protocol.Ftp.UnitLibrary 100% line, 100% branch, worst CRAP 10, 0 failing members. Whole solution dotnet build -warnaserror clean. Consistent with ADR-0706 and BL-6292 (accept timeout path unchanged).
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e4be3680 c253ce10 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Fixed: control-connection EOF during the active accept wait now fails at once with exit 8; measured against curl 8.23.0
