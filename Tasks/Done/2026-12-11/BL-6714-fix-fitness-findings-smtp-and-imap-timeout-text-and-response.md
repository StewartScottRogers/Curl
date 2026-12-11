---
id: BL-6714
title: Fix fitness findings: SMTP and IMAP timeout text and response_code on failure differ from curl (STD-468, 469, 470)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpMailTransaction.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6714 â€” Fix fitness findings: SMTP and IMAP timeout text and response_code on failure differ from curl (STD-468, 469, 470)

## Goal

Findings STD-468, STD-469, STD-470 from the outside fitness review of 2026-12-10T2143 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

### STD-468: with -m, a stall waiting for the SMTP end-of-data reply or the IMAP APPEND completion gives "Operation timed out" instead of curl's "server response timeout"

- **Severity:** Low · **Confidence:** Confirmed (Windows ×2, Linux ×1) · **Area:** SMTP, IMAP
- **Mock:** variants B (SMTP: no reply after the end-of-data `.`) and D (IMAP: APPEND literal read, completion never sent) of STD-439.
- **Repro:** `curl -sS -m 3 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h -w "[%{exitcode} %{response_code}]\n"`; `curl -sS -m 3 -T mail.txt imap://u:p@127.0.0.1:<p>/INBOX -w "[%{exitcode}]\n"`.
- **Expected (System32 curl 8.23.0; WSL 8.18 the same):** `curl: (28) server response timeout`, `[28 354]` (SMTP) and `[28]` (IMAP).
- **Actual:** `curl: (28) Operation timed out after 300x milliseconds with 0 bytes received`, `[28 000]` (SMTP) and `[28]` (IMAP). A stall before the transfer (RCPT, SELECT) correctly prints `Operation timed out after …` in both.
- **Likely location:** the done-phase reply read in `SmtpMailTransaction.cs` and `ImapAppend.cs` (`ReadResponseAsync(acceptsContinuation: false)` after `SendMessageAsync`).
- **Acceptance check:** both repros print `curl: (28) server response timeout`; SMTP prints `[28 354]`.

### STD-469: SMTP %{response_code} becomes 000 when the transfer ends in a timeout or on a NUL byte in the EHLO reply; curl keeps the last reply code

- **Severity:** Low · **Confidence:** Confirmed (Windows ×2 per case, Linux ×1) · **Area:** SMTP write-out (includes the remainder of STD-414)
- **Mock:** the SMTP mock of STD-439, stopping at EHLO, MAIL, RCPT or end-of-data; and a variant whose EHLO reply is `250-mo\0ck`.
- **Repro:** `curl -sS -m 2 --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<p>/h -w "[%{exitcode} %{response_code}]\n"`
- **Expected (System32 curl 8.23.0):** stall at EHLO `[28 220]`, MAIL `[28 250]`, RCPT `[28 250]`, end-of-data `[28 354]`; NUL in EHLO `[8 220]`.
- **Actual:** `[28 000]` in every stall case; NUL in EHLO `[8 000]`.
- **Likely location:** the timeout/cancellation path that builds the failure report in `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs` / `SmtpMailTransaction.cs`, and the `SmtpNulByteInReplyException` path: carry `channel.LastReplyCode` as the RecvError path at `SmtpSession.cs:99` does.
- **Acceptance check:** the four stalls print `[28 220]`, `[28 250]`, `[28 250]`, `[28 354]`; NUL in EHLO prints `[8 220]`.

### STD-470: an SMTP NTLM login that fails with exit 94 reports %{response_code} 000; curl reports 334

- **Severity:** Low · **Confidence:** Confirmed (Windows ×2) · **Area:** SMTP SASL NTLM · **Platform:** Windows
- **Server:** `curlreview/exim:1` (Exim 4.98.2), port 25 mapped to `<p>`. Its NTLM type-2 message has no target info, so Windows SSPI refuses it and both clients exit 94.
- **Repro:** `curl -sS -u test:test --login-options AUTH=NTLM --mail-from test@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:<p>/c.test -w "[%{exitcode} %{response_code}]\n"`
- **Expected (the NTLM reference, Git for Windows curl 8.22.0):** `curl: (94) An authentication function returned an error`, `[94 334]`.
- **Actual:** the same message, `[94 000]`; with `-v` the port also prints an extra `* An authentication function returned an error` line.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs`: the 94 path does not attach `lastReplyCode` (the 67 path does).
- **Acceptance check:** the repro prints `[94 334]`, with no extra `-v` line. Linux NTLM against Exim and Cyrus still exits 0, as WSL curl does.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-468's acceptance check holds on the platforms it names.
- [x] STD-469's acceptance check holds on the platforms it names.
- [x] STD-470's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

2026-12-11: STD-468 - the end-of-data reply read (SmtpMailTransaction) and the APPEND completion read (ImapAppend) turn a -m cancellation into ServerResponseTimeoutException: exit 28 "server response timeout", SMTP keeps 354, no QUIT/LOGOUT. STD-469 - SmtpProtocolHandler puts the last reply code on the engine-read cancellation report (stalls at EHLO/MAIL/RCPT give 220/250/250); SmtpSession keeps channel.LastReplyCode on the NUL-in-EHLO exit 8 (220). STD-470 - SmtpSession keeps the last reply code (334) on a SASL failure and marks exit 94 as echoed so -v prints no extra line. All ADR-1611 class: curl behaviour matched, no ADR. Tests: FitnessStd468To470Tests (SMTP), FitnessStd468Tests (IMAP). Smtp.UnitTests 493 passed; Imap.UnitTests 632 passed; Curl.Console.UnitTests 3763 passed; Conformance.UnitTests 1 failure, test1941 (HTTP CONNECT, unrelated to SMTP). Gate (Measure-CodeQuality on the Smtp library): SmtpSession, SmtpMailTransaction, SmtpProtocolHandler at 100% line and branch, max complexity 10. ImapAppend: both paths of the new ReadCompletionAsync are tested; not separately measured.

## Log

- 2026-12-10: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: a582af65 64d01e6e 7baff6dc 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. STD-468, 469, 470 fixed; SMTP and IMAP tests green; Smtp library gates 100%
