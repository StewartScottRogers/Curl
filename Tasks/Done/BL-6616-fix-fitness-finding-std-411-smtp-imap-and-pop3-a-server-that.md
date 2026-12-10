---
id: BL-6616
title: Fix fitness finding STD-411: SMTP, IMAP and POP3: a server that never answers QUIT or LOGOUT makes the port wait 120 s past -m, and on failure the real exit code is replaced by 28
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpControlChannel.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Session.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd411Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6616 â€” Fix fitness finding STD-411: SMTP, IMAP and POP3: a server that never answers QUIT or LOGOUT makes the port wait 120 s past -m, and on failure the real exit code is replaced by 28

## Goal

STD-411 from the outside fitness review of 2026-12-10T1200 no longer reproduces: SMTP, IMAP and POP3: a server that never answers QUIT or LOGOUT makes the port wait 120 s past -m, and on failure the real exit code is replaced by 28. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-411`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** mail connection shutdown · **Platforms:** Windows, Linux
- **Mock** (TCP on `127.0.0.1:<p>`): SMTP greets `220 mock\r\n`, answers EHLO `250-mock\r\n250 AUTH PLAIN LOGIN\r\n`, MAIL and RCPT `250 OK`, DATA `354 go ahead`, `250 OK queued` after the `.` line, then reads QUIT and never replies, keeping the socket open. IMAP variant: `* OK mock`, CAPABILITY `* CAPABILITY IMAP4rev1`, every tagged command `<tag> OK`, LOGOUT never answered. POP3 variant: `+OK mock`, AUTH PLAIN `+ ` then `+OK`, RETR returns a short message ending `.\r\n`, QUIT never answered.
- **Repro:**
  - `curl -sS -m 10 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h -w "[%{exitcode}]\n"`
  - failure variant: RCPT answered `550 no such user`; same command with and without `-m 10`
  - `curl -sS -m 10 imap://u:p@127.0.0.1:<p>/` and `curl -sS -m 10 pop3://u:p@127.0.0.1:<p>/1`; IMAP failure variants SELECT `NO` (67), UID FETCH `NO` (78), `-X FOO` answered `NO` (21), APPEND refused (25); POP3 RETR `-ERR` (8)
- **Expected** (System32 curl 8.23.0; WSL 8.18 the same): success prints `[0]` and the process exits within about 1 s; the RCPT failure prints `curl: (55) RCPT failed: 550`, exit 55, in about 1 s; the IMAP/POP3 failures exit 67, 78, 21, 25, 8 at once.
- **Actual:** success prints `[0]` at once but the process does not exit for 120 s, even with `-m 10`. Failure with `-m 10`: `curl: (28) Operation timed out after 10xxx milliseconds with 0 bytes received`, exit 28 (the real code is lost). Failure without `-m`: no output, still running after 170 s.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpKeptConnection.cs` (`QuitReplyTimeout = 120 s`, `ShutDownAsync`), `SmtpControlChannel.cs` (`QuitAsync`/`QuitOrKeepAsync`); `Original/Protocols/Imap/…/ImapKeptConnection.cs` (`LogoutReplyTimeout = 120 s`), `ImapSession.cs` (`LogoutAndFailAsync`, `LogoutOrKeepAsync`); `Original/Protocols/Pop3/…/Pop3KeptConnection.cs`, `Pop3Session.cs:420`. Bound the QUIT/LOGOUT wait (curl waits about 1 s), respect `-m`, and never replace the transfer's own exit code.
- **Acceptance check:** the success repro exits 0 within 2 s; the failure repro prints `curl: (55) RCPT failed: 550` and exits 55 within 2 s with and without `-m 10`; the IMAP and POP3 variants exit 0, 67, 78, 21, 25, 8 within 2 s.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the success repro exits 0 within 2 s; the failure repro prints `curl: (55) RCPT failed: 550` and exits 55 within 2 s with and without `-m 10`; the IMAP and POP3 variants exit 0, 67, 78, 21, 25, 8 within 2 s.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd411Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the kept connection's shutdown waited 120 s for QUIT/LOGOUT (SmtpKeptConnection, ImapKeptConnection, Pop3KeptConnection), and the failure path's QUIT/LOGOUT read ran on the transfer's own token, so -m cancelled it and the cancellation replaced the real exit code with 28.
Fix: the wait is one second (curl's disconnect wait); SmtpControlChannel.QuitAsync and the IMAP/POP3 channels' RunShutdownBoundedAsync run QUIT/LOGOUT under a one-second TimeProvider limit linked to the transfer token and swallow the cancellation, restoring the token after, so the transfer's result stands.
Test: FitnessStd411Tests in each of the Smtp, Imap and Pop3 UnitTests projects (never-answering server, immediate-expiry clock, success, failure and kept-connection shutdown).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1f896949 b4d5ec26 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. QUIT/LOGOUT wait bounded to 1 s and never replaces the transfer result
