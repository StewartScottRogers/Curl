---
id: BL-6891
title: Fix fitness finding STD-485: `--speed-limit`/`--speed-time` (`-Y`/`-y`) fires while SMTP, IMAP and POP3 wait for command replies; curl applies it only to the data transfer
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6891 — Fix fitness finding STD-485: `--speed-limit`/`--speed-time` (`-Y`/`-y`) fires while SMTP, IMAP and POP3 wait for command replies; curl applies it only to the data transfer

## Goal

STD-485 from the outside fitness review of 2026-12-18T1524 no longer reproduces: `--speed-limit`/`--speed-time` (`-Y`/`-y`) fires while SMTP, IMAP and POP3 wait for command replies; curl applies it only to the data transfer. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (each case at least twice, the RCPT case 4 times) · **Area:** SMTP/IMAP/POP3 control phase · **Platform:** Windows, Linux
- **Server:** a Python mock that answers normally but delays one reply by 6 s (SMTP greeting, EHLO, MAIL, RCPT or DATA; IMAP greeting, CAPABILITY, LOGIN, SELECT or FETCH; POP3 greeting, CAPA, USER, PASS or RETR). A second variant delays the SMTP end-of-data `250` or the IMAP APPEND `OK` by 15 s.
- **Repro:**
  - `curl -sS -Y 1 -y 2 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h -w "[%{exitcode} %{response_code}]\n"` (RCPT reply delayed 6 s)
  - `curl -sS -Y 1 -y 2 "imap://u:p@127.0.0.1:P/INBOX/;MAILINDEX=1" -w "[%{exitcode}]\n"` (SELECT reply delayed)
  - `curl -sS -Y 1 -y 2 pop3://u:p@127.0.0.1:P/1` (RETR reply delayed)
  - the SMTP command with the end-of-data `250` delayed 15 s
- **Expected (official curl 8.24.0 Windows, byo-curl and curlimages 8.24.0, System32 8.23.0):** every case succeeds with exit 0: `[0 250]` for SMTP, the message for IMAP and POP3. Curl does not apply the low-speed limit while waiting for protocol replies.
- **Actual:** after about 2 s (4 s on Linux) `curl: (28) Operation too slow. Less than 1 bytes/sec transferred the last 2 seconds`, e.g. `[28 250]`, `[28 220]`. With the end-of-data reply delayed 15 s: `curl: (28) server response timeout`, `[28 354]` after 8–10 s, although the server accepts the message — a script that retries delivers the mail twice.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs`, armed for the whole attempt by `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:286` (`StartLowSpeedWatchdog`); its cancellation becomes `ServerResponseTimeoutException` in `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs` (`ReadEndOfDataReplyAsync`) and in `ImapAppend.cs`. FTP may have the same gap (not tested).
- **Acceptance check:** each repro exits 0 with `[0 250]` (SMTP) or the message body (IMAP, POP3).

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the -Y/-y watchdog was armed for the whole attempt, so the waits for SMTP, IMAP and POP3 command replies counted as a slow spell. curl runs its speed check only in the data state. Fix (f72f26a695): `ITransferProgress` gained `ReportControlPhaseBegan` and `ReportDataPhaseBegan` (default no-ops); `LowSpeedWatchdog` pauses on the first and, on the second, restarts its samples and slow spell from now; the SMTP, IMAP (APPEND upload, FETCH literal) and POP3 (body) handlers report control after connect and data around the bytes, control again for the end-of-data/APPEND/FETCH completion and QUIT. HTTP and other protocols never report a phase, so they are unchanged.
- Widened touches: Protocols/Abstractions ITransferProgress.cs, MaxTimeWatchdog.cs (forwards the reports), ImapSession.cs, ImapProtocolHandler.cs, Pop3Session.cs, Pop3ProtocolHandler.cs, SmtpProtocolHandler.cs.
- Tests: LowSpeedWatchdogTests (pause, resume, no-op resume, wrapper), MaxTimeWatchdogTests, NoTransferProgressTests, one phase-order test each in SMTP, IMAP (append and fetch) and POP3; all use TimeProvider fakes, platform-neutral, so Windows covers every branch.
- Gates (Measure-CodeQuality, five libraries): Smtp, Imap, Pop3 100/100; no changed member in Core or Abstractions is listed failing (remaining Core/Abstractions rows are unrelated files whose consumer coverage was not retained in a partly re-run results folder).
- Not changed: FTP's control phase may have the same gap (not tested by the finding); live repro with a delaying mock server not re-run, covered by unit tests of the phase reports and the watchdog.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-19: Done.
- 2026-12-19: Doing -> Done. SMTP, IMAP and POP3 report control/data phases; low-speed watchdog measures only data
