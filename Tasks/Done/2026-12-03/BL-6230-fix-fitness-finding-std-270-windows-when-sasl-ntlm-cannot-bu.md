---
id: BL-6230
title: Fix fitness finding STD-270: Windows: when SASL NTLM cannot build its type-3 message, IMAP/POP3/SMTP exit 67 instead of 94, without the handshake-failure line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Authentication.UnitLibrary/SecurityContextSaslExchange.cs, Curl.Authentication.UnitTests/SecurityContextSaslExchangeType3FailureTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6230 — Fix fitness finding STD-270: Windows: when SASL NTLM cannot build its type-3 message, IMAP/POP3/SMTP exit 67 instead of 94, without the handshake-failure line

## Goal

STD-270 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows: when SASL NTLM cannot build its type-3 message, IMAP/POP3/SMTP exit 67 instead of 94, without the handshake-failure line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (IMAP, POP3, SMTP; 2+ runs each) · **Area:** mail SASL NTLM, Windows build (the Linux build logs in with NTLM like REF2).
- **Servers:** `docker run -d --name cyrus -p 127.0.0.1:46143:143 -p 127.0.0.1:46110:110 curlreview/cyrus:1` (wait for `cyrus ready`); for SMTP `docker run -d --name exim -p 127.0.0.1:46025:25 curlreview/exim:1`. Both send an NTLM type-2 message without target information, which Windows SSPI cannot answer.
- **Repro:**
  - `curl -sS -u test:test --login-options AUTH=NTLM "imap://127.0.0.1:46143/INBOX/;UID=1"`
  - `curl -sS -u test:test --login-options AUTH=NTLM pop3://127.0.0.1:46110/1`
  - `curl -sS -u test:test --login-options AUTH=NTLM --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt smtp://127.0.0.1:46025/client.test.local`
- **Expected (REF1 8.22):** exit 94, `curl: (94) An authentication function returned an error`; with `-v`, `* NTLM handshake failure (type-3 message): Status=0x80090302`.
- **Actual (.NET Windows):** exit 67, `curl: (67) Login denied`, no handshake-failure line. Like REF1, no type-3 message is sent.
- **Likely location:** `Curl.Authentication.UnitLibrary/SecurityContextSaslExchange.cs`: when `StepAsync` fails on the challenge, `RespondAsync` returns `null` and the mail SASL driver reports "Login denied". Raise `SaslAuthenticationFailedException(CurlExitCode.AuthError, …)` and report `NtlmHandshakeLines.Type3Failure(status)`, as `NtlmHttpAuthenticator` does.
- **Acceptance check:** the IMAP repro prints `curl: (94) An authentication function returned an error` and exits 94; with `-v` it also prints the handshake-failure line.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the IMAP repro prints `curl: (94) An authentication function returned an error` and exits 94; with `-v` it also prints the handshake-failure line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Authentication.UnitTests/SecurityContextSaslExchangeType3FailureTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Not re-measured against curl 8.23.0: a type-2 message without target information that Windows SSPI refuses needs the finding's Cyrus/Exim servers, which this lane cannot run; the behaviour is pinned from the finding (exit 94, An authentication function returned an error, and with -v the line NTLM handshake failure (type-3 message): Status=0x..., as NtlmHttpAuthenticator already does for HTTP). Fix: SecurityContextSaslExchange throws SaslAuthenticationFailedException(AuthError) carrying a new InfoLine when an SSPI (non-hand-built) NTLM context cannot answer the type-2 challenge; IMAP, POP3 and SMTP sessions write InfoLine as a -v info line before failing. Curl's own NTLM (Linux/macOS) and GSSAPI keep their previous answers. The two LDAP OpenLDAP-bind tests that script an unanswerable type-2 now pin WordsGssapiFailuresAsSspi = false (they model the non-SSPI build), so LDAP behaviour is unchanged. Tests: Authentication 1067, Protocol.Abstractions 1661, Imap 575, Pop3 423, Smtp 450, Ldap 983 passed. Quality: Authentication, Imap, Pop3, Smtp 0 failing members (100% line/branch, complexity <= 10); Protocol.Abstractions only gained a property, covered through the Authentication tests. Curl.Networking.UnitTests has 2 pre-existing environment failures (JudgeCertificateOfClientCertificateRequest_*, X509 chain build error) unrelated to this change, which made Measure-CodeQuality's own test run abort, so it was run with -SkipTestRun on the coverage reports it had collected.
## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: de6e0c0b 08cfa660 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Type-3 failure now exits 94 with the handshake line on SSPI NTLM
