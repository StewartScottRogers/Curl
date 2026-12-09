---
id: BL-6558
title: Fix fitness finding STD-371: Windows --tlsv1.0 with a ceiling of TLS 1.2 or above: a protocol_version alert prints SEC_E_UNSUPPORTED_FUNCTION; curl prints SEC_E_ILLEGAL_MESSAGE
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd371Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6558 — Fix fitness finding STD-371: Windows --tlsv1.0 with a ceiling of TLS 1.2 or above: a protocol_version alert prints SEC_E_UNSUPPORTED_FUNCTION; curl prints SEC_E_ILLEGAL_MESSAGE

## Goal

STD-371 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Windows --tlsv1.0 with a ceiling of TLS 1.2 or above: a protocol_version alert prints SEC_E_UNSUPPORTED_FUNCTION; curl prints SEC_E_ILLEGAL_MESSAGE. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-371`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (error text) · **Confidence:** Confirmed (4 runs) · **Area:** TLS error text, Windows build
- **Server:** `openssl s_server -quiet -www -tls1_3 -accept 127.0.0.1:41303 -cert ok.pem -key leaf.key -cert_chain intOK.pem`, or a mock that sends `15030300020246` (fatal alert 70) after the ClientHello.
- **Repro:**
  - `curl -sS -o NUL --cacert root.pem --ssl-no-revoke --tlsv1.0 --tls-max 1.2 https://localhost:41303/`
  - `curl -sS -o NUL -k --tlsv1.0 https://localhost:<alert-70 mock>/`
- **Expected (System32 curl 8.23.0):** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.` (A relay showed both clients receive the same `15030300020246`.)
- **Actual (.NET):** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported`. With `--tlsv1.1`, `--tls-max 1.0`, `--tls-max 1.1` or `--tlsv1.2 --tls-max 1.2` both clients print UNSUPPORTED_FUNCTION, so curl's rule is: TLS 1.0 minimum with a ceiling of 1.2 or above gives ILLEGAL_MESSAGE.
- **Likely location:** `TlsFailureMessages.SchannelHandBuiltAlertFailure` and `SchannelReceivedAlertStatuses`: the ProtocolVersion entry ignores the offered range.
- **Acceptance check:** both repros print the SEC_E_ILLEGAL_MESSAGE line; `-k --tlsv1.1` against the alert-70 mock still prints SEC_E_UNSUPPORTED_FUNCTION.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] both repros print the SEC_E_ILLEGAL_MESSAGE line; `-k --tlsv1.1` against the alert-70 mock still prints SEC_E_UNSUPPORTED_FUNCTION.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd371Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
