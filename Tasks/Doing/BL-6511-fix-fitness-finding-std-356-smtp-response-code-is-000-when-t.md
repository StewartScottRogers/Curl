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
completed:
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

- [ ] the repros print `[554 8]` and `[220 60]` on Windows and Linux.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests/FitnessStd356Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: af31e59b af1feda0 06ae493a efc6e1b7.
