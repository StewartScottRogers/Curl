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
completed:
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

- [ ] the STARTTLS IMAP repro prints `app` > 0 and `pre` > `app` on Windows and Linux; the first repro prints `pre` at least 5 times `conn`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Imap.UnitTests/ImapTransferTimingsTests.cs`, `Curl.Original.Protocol.Pop3.UnitTests/Pop3TransferTimingsTests.cs`, `Curl.Original.Protocol.Smtp.UnitTests/SmtpTransferTimingsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 46544fb6 a189862a 06ae493a efc6e1b7.
