---
id: BL-6637
title: Fix fitness finding STD-407: Windows: more malformed server records and alerts get a different Schannel status than curl (same family as STD-370)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd407Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6637 â€” Fix fitness finding STD-407: Windows: more malformed server records and alerts get a different Schannel status than curl (same family as STD-370)

## Goal

STD-407 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows: more malformed server records and alerts get a different Schannel status than curl (same family as STD-370). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-407`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (error text; exit 35 matches) · **Confidence:** Confirmed (two full runs, identical 26 differing cases) · **Area:** TLS errors · **Platforms:** Windows
- **Mock:** accepts, reads the ClientHello, `sendall(bytes.fromhex(HEX))`, closes.
- **Repro:** `curl -sS -o NUL <route> https://localhost:P/` with the route named in each row. Lines are `curl: (35) schannel: next InitializeSecurityContext failed: <status>` unless shown.
  - `15090900020228` (alert, record version 0x0909), every route (`--cacert root.pem`, `-k`, `--ssl-no-revoke`, `-k --curves X25519`, `--proxy-cacert`, `-k --tlsv1.0`, `-k --tlsv1.2 --tls-max 1.2`, `--cacert --tlsv1.3`): curl `SEC_E_ILLEGAL_MESSAGE (0x80090326)`; port `SEC_E_INVALID_PARAMETER (0x8009035d)`.
  - `16090900040200000000` (handshake, version 0x0909), `-k --tlsv1.2 --tls-max 1.2`: curl `SEC_E_ILLEGAL_MESSAGE`; port `SEC_E_INVALID_PARAMETER`.
  - `1603030000` (zero-length handshake record), `--cacert`, `-k --curves X25519`, `--proxy-cacert`, `-k --tlsv1.0`, `--cacert --tlsv1.3`: curl `schannel: failed to receive handshake, SSL/TLS connection failed`; port `SEC_E_ILLEGAL_MESSAGE`.
  - `15030300020928` (alert level 9), `--cacert`, `-k --curves X25519`, `--proxy-cacert`, `--cacert --tlsv1.3`: curl `SEC_E_INVALID_TOKEN (0x80090308)`; port `SEC_E_ILLEGAL_MESSAGE`.
  - `8003010001` (SSLv2-format record), `-k`, `--cacert --ssl-no-revoke`, `-k --tlsv1.2 --tls-max 1.2`: curl `SEC_E_INVALID_TOKEN`; port `failed to receive handshake, SSL/TLS connection failed`.
  - `1503030003020a00`, `150303000102` (alert of wrong length), `16020000040e000000` (record version 0x0200), `-k --tlsv1.0`: curl `SEC_E_ILLEGAL_MESSAGE`; port `SEC_E_INVALID_TOKEN`.
  - `15030300020278` (alert 120), `-k --tlsv1.0`: curl `Unknown error (0x80090367) - No common application protocol exists…`; port `SEC_E_ILLEGAL_MESSAGE`.
  - `15030300020100` (warning close_notify), `-k --tlsv1.0`: curl `SEC_E_ILLEGAL_MESSAGE`; port `SEC_I_CONTEXT_EXPIRED (0x00090317)`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`: lines ~372 and ~620 (`ServerRecordVersionAboveTlsException ? SchannelInvalidParameter`) apply the BL-6594 version rule to alert records too; curl gives INVALID_PARAMETER only for a handshake record and not under `--tls-max 1.2`. The other rows need the hand-built record classifier, the `--tlsv1.0` alert mapping (`SchannelReceivedAlertStatuses`), and the SslStream mapping of an SSLv2 header.
- **Acceptance check:** each row prints curl 8.23.0's text.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each row prints curl 8.23.0's text.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd407Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the hand-built client and the SslStream route mapped malformed records by one rule (a version above 3 is SEC_E_INVALID_PARAMETER, anything else malformed is SEC_E_INVALID_TOKEN) and read alerts and empty records more simply than Schannel. Fix: TlsHandshakeFailure.MalformedRecordContentType (set from the record header, a wrong-length alert and an alert whose level is not 1 or 2) feeds TlsFailureMessages.SchannelMalformedRecordFailure: an alert record with version above 3, or any such record under a TLS 1.2 ceiling, is SEC_E_ILLEGAL_MESSAGE; a malformed record of a TLS content type under a TLS 1.0 minimum is SEC_E_ILLEGAL_MESSAGE; an invalid alert level is SEC_E_INVALID_TOKEN; a zero-length handshake record is an unacceptable record (failed to receive handshake); under a TLS 1.0 minimum close_notify is SEC_E_ILLEGAL_MESSAGE and no_application_protocol keeps its status. SslStream route: ConnectionStream names an alert first record and an SSLv2 0x80 header (ServerSslv2RecordException, SEC_E_INVALID_TOKEN); TlsFailureMessages.SchannelSslConnectError(exception, maximumVersion) applies the alert and TLS 1.2 ceiling rule. Tests: Networking FitnessStd407Tests (a row per case; SslStream end-to-end rows Windows-only) and Tls13ClientConnectionTests. Not verified: no live run against System32 curl.exe; the rows are the finding's measured answers. Rows not listed in the finding keep their earlier answers. No ADR needed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 44fe40cd a61ac72f 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. STD-407 rows print curl 8.23.0's Schannel statuses on the hand-built and SslStream routes
