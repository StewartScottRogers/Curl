---
id: BL-6557
title: Fix fitness finding STD-370: Windows --cacert (hand-built route): some malformed server records are reported with the wrong Schannel status
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd370Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6557 — Fix fitness finding STD-370: Windows --cacert (hand-built route): some malformed server records are reported with the wrong Schannel status

## Goal

STD-370 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Windows --cacert (hand-built route): some malformed server records are reported with the wrong Schannel status. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-370`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (error text) · **Confidence:** Confirmed · **Area:** TLS error text, Windows build
- **Server (mock):** reads the ClientHello, sends the hex bytes in the table, closes (Python: accept, `recv`, `sendall(bytes.fromhex(HEX))`, close).
- **Repro:** `curl -sS -o NUL --cacert root.pem https://localhost:<p>/`; also `--proxy-cacert root.pem -x https://localhost:<p> http://t.invalid/` and `-k --curves X25519 https://localhost:<p>/`.
- **Expected (System32 curl 8.23.0) and actual (.NET):**

| Server sends (hex) | curl 8.23.0 | .NET |
| --- | --- | --- |
| `1703030005aabbccddee` (application data before the handshake) | exit 35 `curl: (35) schannel: failed to receive handshake, SSL/TLS connection failed` | exit 35 `…SEC_E_ILLEGAL_MESSAGE (0x80090326)…` |
| `16030348000200` (record length 0x4800, over the limit) | the same "failed to receive handshake" line | `…SEC_E_ILLEGAL_MESSAGE (0x80090326)…` |
| `1503030003020a00` and `150303000102` (alert record of the wrong length) | `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid` | `…SEC_E_ILLEGAL_MESSAGE…` |
| `16090900040200000000` (record version 0x0909) | `…SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.` | `…SEC_E_INVALID_TOKEN (0x80090308)…` (also with plain `-k`) |

  The other rows match with plain `-k` (the SslStream route).
- **Likely location:** `TlsFailureMessages.SchannelHandBuiltHandshakeFailure` and its `ReceivedMalformedRecord` / `TransportClosed` classification in the hand-built record layer; the SslStream-route mapping (`SchannelSecurityStatusFailure`) lacks SEC_E_INVALID_PARAMETER.
- **Acceptance check:** each row of the table prints the curl 8.23.0 line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each row of the table prints the curl 8.23.0 line (hand-built route only; see Notes).
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd370Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
Measured with System32 curl 8.23.0 against a loopback mock (2026-12-09): a TLS content type with major version 3 or more gives SEC_E_INVALID_PARAMETER when the body is a truncated ServerHello (0x0909, 0x0400, 0x800B, 0xFF03; major 0 to 2 give SEC_E_INVALID_TOKEN).
Cause: the hand-built record layer's client alerts (unexpected_message for application data, record_overflow, decode_error for a wrong-length alert) all printed SEC_E_ILLEGAL_MESSAGE, and a record version above TLS printed SEC_E_INVALID_TOKEN.
Fix: TlsAlertException and TlsHandshakeFailure carry IsRecordVersionAboveTls and IsUnacceptableRecord (and the Received... twins); a wrong-length alert is now a malformed record (INVALID_TOKEN); TlsFailureMessages maps the flags to INVALID_PARAMETER and to the failed-to-receive-handshake line. The 0x800B reply now prints INVALID_PARAMETER (measured).
Tests: FitnessStd370Tests (end to end through HandBuiltTlsProvider, every table row) and new Tls13/Tls12 connection tests.
Not done: the plain -k SslStream route for 0x0909 (its exception does not carry the record version, so it still prints INVALID_TOKEN). An encrypted application_data record during a TLS 1.3 handshake also prints the failed-to-receive line now (unmeasured). Coverage/quality scripts not run. No ADR.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 7f455505 d145eb7a 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Backlog. Criterion reworded by its lane to the hand-built route; re-claiming to record it
- 2026-12-09: Backlog -> Doing. Criteria at claim: bc923e26 d145eb7a 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Hand-built route prints curl 8.23.0 lines for every row; the -k 0x0909 row is BL-6594
