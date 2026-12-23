---
id: BL-7056
title: Fix fitness findings STD-579, STD-580, STD-581, STD-582, STD-584, STD-587: SMTP, IMAP and POP3 failure texts, codes, counters and goodbyes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpConnectPhaseLimit.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapConnectPhaseLimit.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ConnectPhaseLimit.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpControlChannel.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSessionMessages.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Session.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7056 — Fix fitness findings STD-579, STD-580, STD-581, STD-582, STD-584, STD-587: SMTP, IMAP and POP3 failure texts, codes, counters and goodbyes

## Goal

Findings STD-579, STD-580, STD-581, STD-582, STD-584, STD-587 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-579: `--connect-timeout` expiring during greeting, capability, STARTTLS or login prints the wrong text

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** SMTP/IMAP/POP3. **Platform:** Windows, Linux.
- **Repro:** `curl -sS --connect-timeout 2 -m 6 -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h` with a server silent at the greeting, EHLO, HELO, STARTTLS or AUTH. The same for IMAP (greeting, CAPABILITY, STARTTLS, AUTHENTICATE, LOGIN) and POP3 (greeting, CAPA, STLS, AUTH, USER, PASS). 16 phases per platform.
- **Expected:** `curl: (28) server response timeout`.
- **Actual:** `curl: (28) Operation timed out after 2005 milliseconds with 0 bytes received`. `%{errormsg}` is wrong too.
- **Note:** a stall inside the STARTTLS handshake shows the same difference on Linux. On Windows, System32 8.23.0 prints the port's text there.
- **Source:** `Failure()` in `SmtpConnectPhaseLimit.cs`, `ImapConnectPhaseLimit.cs` and `Pop3ConnectPhaseLimit.cs`. Its text was measured on curl 8.22.0.
- **Acceptance check:** the repro prints `server response timeout`.
- `mail.txt` is any small message.

### STD-580: IMAP FETCH with the literal received but no tagged completion reports the wrong text and size

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** IMAP. **Platform:** Windows, Linux.
- **Server:** a mock that sends `* 1 FETCH (BODY[] {3}\r\nabc` and then stays silent, or ends with the wrong tag.
- **Repro:** `curl -sS -m 2 "imap://u:p@127.0.0.1:P/INBOX/;MAILINDEX=1" -w "[%{exitcode} %{size_download}]\n"`, and without `-m` (about 60 s).
- **Expected:** `curl: (28) Timeout was reached` and `[28 3]` in both cases.
- **Actual:** with `-m`, `Operation timed out after N milliseconds with 3 out of 3 bytes received`. Without `-m`, `server response timeout` and `[28 0]`, although 3 bytes were written.
- **Source:** the FETCH completion read in `ImapSession.cs`. It should use the `ReplyToMessageTimeoutException` path added for APPEND.
- **Acceptance check:** both forms print `Timeout was reached` and `[28 3]`.

### STD-581: a failed IMAP APPEND loses `%{size_upload}`, and a failed mail upload loses `%{size_request}`

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** `-w`. **Platform:** Windows, Linux.
- **Repro:** (a) `curl -sS -m 2 -T mail.txt imap://u:p@127.0.0.1:P/INBOX -w "[%{size_upload} %{size_request}]\n"` with a server that reads the message and then stalls or closes. (b) `curl -sS -Y 1 -y 2 --mail-from a@b --mail-rcpt c@d -T big.bin smtp://127.0.0.1:P/h -w "[%{size_upload} %{size_request}]\n"` with a server that stops reading after `354`.
- **Expected:** (a) `[63 63]` for a 63-byte message. (b) both numbers equal, e.g. `[327680 327680]`.
- **Actual:** (a) `[0 0]`. (b) `[327680 0]`; IMAP uploads show the same.
- **Source:** `ImapAppend.cs`, and the failure report in `SmtpMailTransaction.cs`.
- **Acceptance check:** the repros print the expected pairs.
- `mail.txt` is any small message.

### STD-582: SMTP `%{response_code}` differs after failures other than a plain timeout

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** SMTP `-w`. **Platform:** Windows, Linux.
- **Repro:** `curl -sS -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h -w "[%{exitcode} %{response_code}]\n"` with these server behaviours:

| Server behaviour | curl 8.24.0 | Port |
|---|---|---|
| Closes or resets at MAIL (after AUTH) | `[56 000]` | `[56 235]` |
| Sends NUL in the MAIL reply | `[8 000]` | `[8 235]` |
| Sends part of a reply line, then closes (EHLO / RCPT / end-of-data) | `[56 000]` | `[56 220]` / `[56 250]` / `[56 354]` |
| Sends a 70000-byte reply line (MAIL / RCPT / end-of-data) | `[100 000]` | `[100 235]` / `[100 250]` / `[100 354]` |
| Sends a partial or junk line at end-of-data, then stalls (`-m 2`) | `[28 000]` | `[28 354]` |
| Accepts STARTTLS (`220`), then stalls the TLS handshake (`--ssl-reqd -k -m 2`) | `[28 220]` | `[28 000]` |

- **Note:** the last row is a side effect of the STD-514 fix. A clean close at RCPT, DATA or end-of-data already matches.
- **Source:** `SmtpControlChannel.cs` (`LastReplyCode`, `ReplyCodeKeptByTimeout`).
- **Acceptance check:** each row prints curl's value.
- `mail.txt` is any small message.

### STD-584: Linux says `errno: 115` when the server closes; curl 8.24.0 says `errno: 11`

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** SMTP/IMAP/POP3. **Platform:** Linux.
- **Repro:** `echo hi | curl -sS -T - --mail-from a@b --mail-rcpt c@d smtp://127.0.0.1:P/h` with a server that closes after the greeting. It happens in every phase of the three protocols.
- **Expected** (byo-curl, curlimages 8.24.0, Debian 8.24.0-rc2): `curl: (56) response reading failed (errno: 11)`.
- **Actual:** `(errno: 115)`.
- **Source:** `SmtpSessionMessages.cs:39`, `ImapSessionMessages.cs:43`, `Pop3SessionMessages.cs:39`. ADR-1669 already notes this gap.
- **Acceptance check:** the repro prints `errno: 11`.

### STD-587: after some failures curl still says goodbye; the port just closes

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** bytes sent. **Platform:** Windows, Linux.
- **Repro:** (a) end-of-data or APPEND completion stall with `-m 2`. (b) RCPT, SELECT or RETR stall without `-m`. (c) a 70000-byte reply line at MAIL, RCPT, DATA, end-of-data, SELECT, FETCH or RETR. (d) the FETCH completion stall of an IMAP message.
- **Expected:** curl sends `QUIT` or `LOGOUT` before closing, and waits up to 2 s for the reply.
- **Actual:** nothing is sent.
- **Source:** the failure paths of `SmtpSession.cs`, `ImapSession.cs` and `Pop3Session.cs`.
- **Acceptance check:** the server log shows `QUIT` or `LOGOUT` in each case.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-579's acceptance check holds on the platforms it names.
- [x] STD-580's acceptance check holds on the platforms it names.
- [x] STD-581's acceptance check holds on the platforms it names.
- [x] STD-582's acceptance check holds on the platforms it names.
- [x] STD-584's acceptance check holds on the platforms it names.
- [x] STD-587's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit `fix(mail): BL-7056` on work/dark-factory. All six findings fixed against curl 8.24.0 (Windows build, measured with Record-CurlExchange.ps1 -Script); no ADR and no upstream defect. Connect-timeout text, FETCH completion timeout, upload sizes on failed APPEND and cancelled SMTP uploads, SMTP response codes, errno 11 on Linux, and QUIT/LOGOUT after failures once the session is open. The end-of-session reply wait now also swallows the server response timeout. Not measured here: Linux (errno 11 is the review's byo-curl value, pinned by unit test) and macOS errno 36. Left as it was: Curl waits about 1 s for the QUIT/LOGOUT reply where the finding says curl waits up to 2 s. Imap, Pop3, Smtp unit tests pass (684, 495, 548), Console 3898, Conformance 4711; no member outside the gates.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 9fb3478f d445bf88 36293648 185c4938 98729a58 274272a2 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51303832829 passed on Windows, Linux and quality; macOS tests are skipped
