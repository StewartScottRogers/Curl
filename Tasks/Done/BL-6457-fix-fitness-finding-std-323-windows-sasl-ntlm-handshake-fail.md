---
id: BL-6457
title: Fix fitness finding STD-323: Windows SASL NTLM handshake-failure line shows `Status=0x80090305` where curl shows `0x80090302`
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/NtlmHandshakeLines.cs, Security/Authentication/Curl.Authentication.UnitTests/FitnessStd323Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6457 — Fix fitness finding STD-323: Windows SASL NTLM handshake-failure line shows `Status=0x80090305` where curl shows `0x80090302`

## Goal

STD-323 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows SASL NTLM handshake-failure line shows `Status=0x80090305` where curl shows `0x80090302`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-323`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (IMAP and SMTP, 2 runs each) · **Area:** mail SASL NTLM, Windows build
- **Servers:** Cyrus `curlreview/cyrus:1` (imap 143) and Exim `curlreview/exim:1` (smtp 25), user `test`/`test`. Their NTLM type-2 messages have no target info, which Windows SSPI cannot answer.
- **Repro:** `curl-port -v -s -u test:test --login-options AUTH=NTLM "imap://127.0.0.1:<imap>/INBOX/;UID=1" 2>&1 | grep handshake`, and for SMTP `curl-port -v -s -u test:test --login-options AUTH=NTLM --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:<smtp>/c 2>&1 | grep handshake`
- **Expected (Git for Windows curl 8.22, the NTLM reference):** `* NTLM handshake failure (type-3 message): Status=0x80090302`
- **Actual:** `* NTLM handshake failure (type-3 message): Status=0x80090305`. Exit 94 matches.
- **Likely location:** `Security/Authentication/Curl.Authentication.UnitLibrary/NtlmHandshakeLines.cs`, `SspiCodeOf`, maps `SecurityContextStatus.NoMechanism` to 0x80090305 (SEC_E_SECPKG_NOT_FOUND); pass through the status SSPI actually returned (SEC_E_UNSUPPORTED_FUNCTION).
- **Acceptance check:** both repros print `Status=0x80090302`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print `Status=0x80090302`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Authentication/Curl.Authentication.UnitTests/FitnessStd323Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: d60f81e5 59ce62fb 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. NoMechanism now maps to SEC_E_UNSUPPORTED_FUNCTION 0x80090302 in the NTLM handshake-failure line
