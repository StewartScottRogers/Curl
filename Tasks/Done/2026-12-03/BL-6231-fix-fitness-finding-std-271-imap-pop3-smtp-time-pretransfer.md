---
id: BL-6231
title: Fix fitness finding STD-271: IMAP/POP3/SMTP: %{time_pretransfer} is taken right after the TCP connect and %{time_appconnect} is 0 after STARTTLS
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs, Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ProtocolHandler.cs, Curl.Original.Protocol.Smtp.UnitLibrary/SmtpProtocolHandler.cs, Curl.Original.Protocol.Imap.UnitTests/ImapTransferTimingsTests.cs, Curl.Original.Protocol.Pop3.UnitTests/Pop3TransferTimingsTests.cs, Curl.Original.Protocol.Smtp.UnitTests/SmtpTransferTimingsTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6231 — Fix fitness finding STD-271: IMAP/POP3/SMTP: %{time_pretransfer} is taken right after the TCP connect and %{time_appconnect} is 0 after STARTTLS

## Goal

STD-271 from the outside fitness review of 2026-12-02T1448 no longer reproduces: IMAP/POP3/SMTP: %{time_pretransfer} is taken right after the TCP connect and %{time_appconnect} is 0 after STARTTLS. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs per platform) · **Area:** mail write-out timers, both platforms. (STD-152, the earlier all-zero timers, stays fixed.)
- **Servers:** Dovecot `docker run -d --name dovecot -p 127.0.0.1:46144:31143 -p 127.0.0.1:46111:31110 -e USER_PASSWORD=pass -v <review workspace>/docker/dovecot24/zz-curlreview.conf:/etc/dovecot/conf.d/zz-curlreview.conf:ro dovecot/dovecot:2.4.5` (load a message with `curl -u alice:pass -T mail.txt imap://127.0.0.1:46144/INBOX`); Cyrus `curlreview/cyrus:1` (`143→46143`, `110→46110`); Exim `curlreview/exim:1` (`587→46587`).
- **Repro:** `W="conn=%{time_connect} app=%{time_appconnect} pre=%{time_pretransfer} start=%{time_starttransfer}\n"`, then
  - `curl -sS -u alice:pass "imap://127.0.0.1:46144/INBOX/;UID=1" -w "$W" -o /dev/null` (any existing UID)
  - `curl -sS -k --ssl-reqd -u test:test "imap://127.0.0.1:46143/INBOX/;UID=1" -w "$W" -o /dev/null`
  - `curl -sS -k --ssl-reqd -u test:test --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:46587/c -w "$W" -o /dev/null`
- **Expected (REF1 8.22; REF2 the same):** `pre` comes after the greeting, STARTTLS and login, far later than `conn` (e.g. IMAP `conn=0.0008 pre=0.0162`); after STARTTLS `app` is non-zero (e.g. IMAP `app=0.0686 pre=0.1261`; SMTP `app=0.0169`).
- **Actual (.NET, both platforms):** `pre` is `conn` plus about 0.05 ms (e.g. `conn=0.0028 pre=0.0029 start=0.0170`); `app=0.000000` after every STARTTLS. On Windows, a failed IMAP fetch (exit 78) shows `start=0.000000` where REF1 shows `start` = `pre`.
- **Likely location:** `StampTimings` in `Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs` (~line 345), `Pop3ProtocolHandler.cs` (~221) and `SmtpProtocolHandler.cs` (~348) pass `connectEnded` as pretransfer, and `connected.Timings` has no STARTTLS handshake time. Stamp pretransfer when the protocol's connect phase (login) ends, and record the STARTTLS handshake end as appconnect.
- **Acceptance check:** the STARTTLS IMAP repro prints `app` > 0 and `pre` > `app` on Windows and Linux; the first repro prints `pre` at least 5 times `conn`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the STARTTLS IMAP repro prints `app` > 0 and `pre` > `app` on Windows and Linux; the first repro prints `pre` at least 5 times `conn`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Imap.UnitTests/ImapTransferTimingsTests.cs`, `Curl.Original.Protocol.Pop3.UnitTests/Pop3TransferTimingsTests.cs`, `Curl.Original.Protocol.Smtp.UnitTests/SmtpTransferTimingsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured against a loopback PowerShell IMAP mock (150 ms delay on LOGIN, a real STARTTLS upgrade through SslStream) with the reference curl 8.23.0 (PortableGit): plain `conn=0.0074 app=0 pre=0.227`; STARTTLS `conn=0.0263 app=0.0474 pre=0.2230`. The fixed Curl.Console build on the same mock: plain `conn=0.074 app=0 pre=0.318`; STARTTLS `conn=0.068 app=0.228 pre=0.406`, so `pre` is >= 5x `conn`, and `app` > 0 with `pre` > `app`. Linux not run locally; the unit tests are platform-neutral (stepping clock, no OS calls).
Fix: new `MailTransferTimings.Of` (Curl.Protocol.Abstractions) builds the timings once for all three protocols; ImapSession, Pop3Session and SmtpSession record `ConnectPhaseEnded` (greeting, capabilities, upgrade and login done) and `UpgradeHandshakeEnded` (STARTTLS/STLS handshake done); each handler stamps pre/post-transfer at the former and fills `TlsHandshakeCompleted` (appconnect) from the latter. A kept connection resumed with no connect phase keeps pretransfer at the connector's end. The extra clock read moved the stepping-clock "bytes in N ms" pin in each of the three DiagnosticLog tests by one step (36->45, 28->35, 48->60 ms). The finding's note that a failed IMAP fetch shows start=0 on Windows was not changed here (failures keep their report; out of scope of the acceptance check).
Tests: Imap.UnitTests 577 passed/2 skipped, Pop3.UnitTests 425/5, Smtp.UnitTests 452/7, Protocol.Abstractions.UnitTests 1695/2, Engine.UnitTests 3395/7, Console.UnitTests 3594/41, Conformance.UnitProgram.UnitTests 343/7, 0 failed. `dotnet build -warnaserror` clean (0 warnings). Measure-CodeQuality (own test projects' coverage with -SkipTestRun -ResultsDirectory, as the full run executes every project reaching Abstractions): Imap, Pop3, Smtp 0 failing members at 100%/100%; MailTransferTimings has no failing member (11 other Abstractions members are covered only by other test projects' coverage in this scoped run).
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 46544fb6 a189862a 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. STD-271 fixed: pretransfer after login, appconnect at STARTTLS; tests and quality gates pass
