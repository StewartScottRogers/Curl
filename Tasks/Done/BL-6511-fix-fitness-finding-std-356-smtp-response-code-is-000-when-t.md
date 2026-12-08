---
id: BL-6511
title: Fix fitness finding STD-356: SMTP `%{response_code}` is 000 when the greeting is refused or the STARTTLS handshake fails
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd356Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6511 — Fix fitness finding STD-356: SMTP `%{response_code}` is 000 when the greeting is refused or the STARTTLS handshake fails

## Goal

STD-356 from the outside fitness review of 2026-12-07T0124 no longer reproduces: SMTP `%{response_code}` is 000 when the greeting is refused or the STARTTLS handshake fails. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-356`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 2; curl 8.23.0 in byo-curl agrees with the reference) · **Area:** SMTP write-out (a sibling of STD-318, which fixed the STARTTLS-refused and injection paths)
- **Mocks:** (a) greets with `554 no service\r\n`. (b) greets `220 mock ESMTP`, answers EHLO with `250-mock`, `250-STARTTLS`, `250-AUTH PLAIN LOGIN`, `250 8BITMIME`, answers STARTTLS with `220 go ahead`, then starts TLS with a self-signed certificate.
- **Repro:**
  - `curl-port -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<a>/h -w "[%{response_code} %{exitcode}]\n"`
  - `curl-port -sS --ssl-reqd -u user:SECRET --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:<b>/h -w "[%{response_code} %{exitcode}]\n"` (no `-k`, so verification fails; `--ssl` gives the same)
- **Expected (System32 curl 8.23.0, WSL curl 8.18):** (a) `curl: (8) Got unexpected smtp-server response: 554` and `[554 8]`; (b) `curl: (60) …` and `[220 60]`.
- **Actual:** `[000 8]` and `[000 60]`; stderr, exit codes and wire bytes match. IMAP and POP3 in the same situations already match (000 in both curls).
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs`: the greeting failure (around line 222) returns `TransferResult.Failure(CurlExitCode.WeirdServerReply, …)` without `Report = new TransferReport { ResponseCode = greeting.Code }`; `UpgradeAsync` (around line 319) returns `secured`'s failure without the STARTTLS reply's 220.
- **Acceptance check:** the repros print `[554 8]` and `[220 60]` on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repros print `[554 8]` and `[220 60]` on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd356Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `SmtpSession.OpenAsync` returned the exit 8 failure for a refused greeting, and `UpgradeAsync` the TLS provider's failure (exit 60), without a `TransferReport`, so `%{response_code}` fell back to 000. Fix: the greeting failure reports the greeting's code; the failed handshake reports 220, the accepted STARTTLS reply. Both in `SmtpSession.cs`.

Measured (Windows, System32 curl 8.23.0 Schannel and Curl's Debug build, against a PowerShell loopback SMTP stand-in): (a) 554 greeting gives `curl: (8) Got unexpected smtp-server response: 554` and `[554 8]` in both; (b) STARTTLS then a self-signed certificate with `--ssl-reqd -u user:SECRET` gives `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT ...` and `[220 60]` in both. Before the fix Curl printed 000 (the finding). Tests: new `FitnessStd356Tests` (greeting 554, handshake failure 220); two existing tests updated to expect the Report; `FitnessStd324Tests` got one case so the null-Report branch of `WithColonReplyLines` stays covered. Smtp unit tests 465 pass; `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Smtp.UnitLibrary` lists nothing (100% line and branch); whole-solution fast tests exit 0; `dotnet build -warnaserror` clean.

Linux was verified afterwards, see the 2026-12-07 line below.

Cause: `SmtpSession.OpenAsync` returned the exit 8 failure for a refused greeting, and `UpgradeAsync` the TLS provider's failure (exit 60), without a `TransferReport`, so `%{response_code}` fell back to 000. Fix: the greeting failure reports the greeting's code; the failed handshake reports 220, the accepted STARTTLS reply. Both in `SmtpSession.cs`.

Measured (Windows, System32 curl 8.23.0 Schannel and Curl's Debug build, against a PowerShell loopback SMTP stand-in): (a) 554 greeting gives `curl: (8) Got unexpected smtp-server response: 554` and `[554 8]` in both; (b) STARTTLS then a self-signed certificate with `--ssl-reqd -u user:SECRET` gives `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT ...` and `[220 60]` in both. Before the fix Curl printed 000 (the finding). Tests: new `FitnessStd356Tests` (greeting 554, handshake failure 220); two existing tests updated to expect the Report; `FitnessStd324Tests` got one case so the null-Report branch of `WithColonReplyLines` stays covered. Smtp unit tests 465 pass; `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Smtp.UnitLibrary` lists nothing (100% line and branch); whole-solution fast tests exit 0; `dotnet build -warnaserror` clean.

Linux was verified afterwards, see the 2026-12-07 line below.
2026-12-07 Linux check (WSL 2 Ubuntu, curl 8.18.0 OpenSSL 3.5.5 against Curl's Release build of this tree, a C# file-based SMTP stand-in on loopback): (a) 554 greeting, both print `curl: (8) Got unexpected smtp-server response: 554`, stdout `[554 8]`, exit 8; (b) STARTTLS accepted then a self-signed certificate, `--ssl-reqd -u user:SECRET`, both print `curl: (60) SSL: certificate subject name 'localhost' does not match target hostname '127.0.0.1'` plus the same help text, stdout `[220 60]`, exit 60. Stdout, stderr and exit code are identical between curl and Curl in both cases.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: af31e59b af1feda0 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Greeting-refused and STARTTLS-handshake-failed SMTP sessions report 554 and 220 as response_code
