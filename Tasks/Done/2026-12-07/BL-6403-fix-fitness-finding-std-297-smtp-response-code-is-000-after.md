---
id: BL-6403
title: Fix fitness finding STD-297: SMTP `%{response_code}` is 000 after an AUTH refusal, or after a missing STARTTLS under `--ssl-reqd`; curl reports the last reply code
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSession.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpResponseCodeAfterRefusalTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6403 — Fix fitness finding STD-297: SMTP `%{response_code}` is 000 after an AUTH refusal, or after a missing STARTTLS under `--ssl-reqd`; curl reports the last reply code

## Goal

STD-297 from the outside fitness review of 2026-12-04T2128 no longer reproduces: SMTP `%{response_code}` is 000 after an AUTH refusal, or after a missing STARTTLS under `--ssl-reqd`; curl reports the last reply code. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-297`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** SMTP write-out
- **Servers:** Exim: `docker run -d --name x-exim -p 127.0.0.1:39567:587 curlreview/exim:1` (user `test`/`test`; built from the review workspace's `docker/exim`; OpenSMTPD, docker-mailserver, James and mox behave the same). A Python mock on `127.0.0.1:39604` that sends `220 hi ESMTP`, answers EHLO with `250-hi` / `250 AUTH PLAIN LOGIN` (no STARTTLS) and everything else with `250 ok`.
- **Repro:**
  ```
  (a) curl -sS smtp://127.0.0.1:39567/c --ssl-reqd -k -u test:wrong --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt -w "[%{response_code}]"
      (also with --login-options AUTH=LOGIN or AUTH=CRAM-MD5, or over smtps://)
  (b) curl -sS --ssl-reqd --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:39604/c -w "[%{response_code}]"
  ```
- **Expected:** (a) REF1 `C:\Windows\System32\curl.exe` 8.23.0 and WSL curl 8.18: `curl: (67) Login denied`, then `[535]`. (b) REF1 and Git curl 8.22: `curl: (64) …`, then `[250]` (the EHLO reply).
- **Actual (.NET, Windows and Linux):** same exit codes and stderr, but `[000]` in both. IMAP and POP3 login failures match the reference.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs`: `Finish` and `TryMechanismsAsync` return `TransferResult.Failure(CurlExitCode.LoginDenied, …)` without `Report.ResponseCode` (compare `SmtpSession.RefusedWithCode`, which sets it); the `--ssl-reqd` no-STARTTLS failure in `SmtpSession.SecureAsync` should carry the EHLO code.
- **Acceptance check:** (a) prints `[535]` and (b) prints `[250]`, exit codes unchanged, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] (a) prints `[535]` and (b) prints `[250]`, exit codes unchanged, on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/SmtpResponseCodeAfterRefusalTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9d939abc caf5034b 06ae493a efc6e1b7.
- 2026-12-05: Measured with curl 8.23.0 (C:\Windows\System32\curl.exe) against a PowerShell loopback SMTP mock, -u test:wrong --mail-from a@b --mail-rcpt c@d -T file -w '[%{response_code}]': AUTH refused with 535 gives exit 67 'Login denied' and [535]; EHLO offering only 'AUTH FOO' (no mechanism chosen) gives exit 67 and [250] (curl keeps the last reply). Curl before: [000] in both; after: [535] and [250]. Missing STARTTLS under --ssl-reqd: curl 8.23.0 reports the EHLO 250 per the finding; Curl now carries ehlo.Code (SmtpSession.SecureAsync). Login-denied failures (SmtpSaslAuthentication.Denied) carry the last reply read; 32 existing tests updated with SmtpRun.LoginDeniedAfter. Smtp UnitTests 448 passed; build -warnaserror clean; Measure-CodeQuality -Library Curl.Original.Protocol.Smtp.UnitLibrary 0 failing members.
- 2026-12-05: Doing -> Done. SMTP response_code is now the last reply after an AUTH refusal or missing STARTTLS
