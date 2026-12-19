---
id: BL-6906
title: Fix fitness findings: SMTP and IMAP timeout text, response_code after a timeout, and login-option error line differ from curl 8.24.0 (STD-514, 515, 516)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6906 - Fix fitness findings: SMTP and IMAP timeout text, response_code after a timeout, and login-option error line differ from curl 8.24.0 (STD-514, 515, 516)

## Goal

Findings STD-514, STD-515, STD-516 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-514: SMTP `%{response_code}` after a timeout before the message body is the last reply code; curl 8.24.0 reports 000

- **Severity:** Low · **Confidence:** Confirmed · **Area:** SMTP write-out · **Platform:** Windows, Linux
- **Server:** a Python SMTP mock that never answers EHLO, MAIL, RCPT, DATA or AUTH (keeping the socket open), one case each.
- **Repro:** `curl -sS -m 2 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h -w "[%{exitcode} %{response_code}]\n"` (plus `-u u:p` for the AUTH stall); also without `-m` at RCPT (exits after 60 s).
- **Expected (official curl 8.24.0 Windows, byo-curl and curlimages 8.24.0):** `[28 000]` in every case. The end-of-data stall keeps `[28 354]`, and a NUL byte in the EHLO reply keeps `[8 220]`. (curl 8.23.0 reported 220/250 here, which is what STD-469 asked for.)
- **Actual:** `[28 220]` at EHLO, `[28 250]` at MAIL, RCPT, DATA and AUTH, also without `-m`.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs` and `SmtpMailTransaction.cs`: the timeout path carries `channel.LastReplyCode` (added for STD-469).
- **Acceptance check:** the five stalls print `[28 000]`; the end-of-data stall still prints `[28 354]` and NUL in EHLO `[8 220]`.

### STD-515: a stall waiting for the SMTP end-of-data reply or the IMAP APPEND completion prints "server response timeout"; curl 8.24.0 prints "Timeout was reached"

- **Severity:** Low · **Confidence:** Confirmed · **Area:** SMTP, IMAP · **Platform:** Windows, Linux
- **Server:** Python mocks that read the message (SMTP after `354`, IMAP after `+ go`) and then never reply.
- **Repro:** `curl -sS -m 3 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h -w "[%{exitcode} %{response_code}]\n"`; `curl -sS -m 3 -T mail.txt imap://u:p@127.0.0.1:P/INBOX -w "[%{exitcode}]\n"`; both also without `-m`.
- **Expected (official curl 8.24.0 Windows, byo-curl and curlimages 8.24.0):** `curl: (28) Timeout was reached`, with `[28 354]` / `[28]`, for `-m 1`, `-m 3`, `-m 8` and without `-m` (after about 62 s). System32 8.23.0 printed `server response timeout`.
- **Actual:** `curl: (28) server response timeout`, same codes. Other stalls (RCPT, SELECT, RETR, greeting) correctly keep `server response timeout`, as curl 8.24.0 does.
- **Likely location:** `SmtpMailTransaction.ReadEndOfDataReplyAsync` (`Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/`) and `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs`.
- **Acceptance check:** both repros print `curl: (28) Timeout was reached`, with and without `-m`.

### STD-516: SMTP with invalid login options (`AUTH=NTLM`, `AUTH=BOGUS`) prints an extra `* URL using bad/illegal format or missing URL` line under `-v`

- **Severity:** Low · **Confidence:** Confirmed · **Area:** SMTP `-v` · **Platform:** Windows, Linux
- **Server:** `curlreview/exim:1`, port 25 published on `127.0.0.1:P`.
- **Repro:** `curl -v -u test:test --login-options AUTH=BOGUS --mail-from test@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:P/c.test`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** only `curl: (3) URL using bad/illegal format or missing URL`, no `*` line for the error.
- **Actual:** an extra `* URL using bad/illegal format or missing URL` before `* closing connection #0`. IMAP and POP3 do not print it.
- **Likely location:** the SMTP login-option failure path in `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs` or `SmtpSession.cs`, which logs the failure as an info line.
- **Acceptance check:** the repro's stderr has no `* URL using` line, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-514's acceptance check holds on the platforms it names.
- [x] STD-515's acceptance check holds on the platforms it names.
- [x] STD-516's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with curlimages/curl:8.24.0 against a PowerShell loopback mock (all three findings reproduced on the branch first):
- STD-514: stalls at EHLO, MAIL, RCPT, DATA, AUTH, with and without -m, give `[28 000]`; the end-of-data stall gives `[28 354]`. Curl now reports 0, or 354 once DATA was accepted (`SmtpControlChannel.ReplyCodeKeptByTimeout`).
- STD-515: SMTP end-of-data and IMAP APPEND completion stalls say `Timeout was reached` with -m and without it (60 s); every other stall keeps `Operation timed out ...` (-m) or `server response timeout` (no -m). New `ReplyToMessageTimeoutException` (Curl.Protocol.Abstractions) derives from `ServerResponseTimeoutException`.
- STD-516: curl 8.24.0 writes no `* URL using bad/illegal format` line for refused login options, nor for a path decoding to CR/NUL (also measured); both now set `IsErrorMessageEchoed`.
- Gates: Smtp 100/100, Imap pass, Abstractions 100/100, worst CRAP 10. Fast tests: Smtp 516, Imap 656, Abstractions green. Real Curl built and re-run against the mock gives the same bytes as curl 8.24.0.

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 6bf0e338 0a9ea6b8 e904ab75 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. SMTP/IMAP timeout text, response_code after a timeout and login-option error line match curl 8.24.0
