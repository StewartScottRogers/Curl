---
id: BL-6485
title: Fix fitness finding STD-331: Windows `--cacert`/`--proxy-cacert`: every handshake failure is reported as SEC_E_ILLEGAL_MESSAGE, and an unknown_ca alert exits 35 where curl exits 60
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd331Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6485 — Fix fitness finding STD-331: Windows `--cacert`/`--proxy-cacert`: every handshake failure is reported as SEC_E_ILLEGAL_MESSAGE, and an unknown_ca alert exits 35 where curl exits 60

## Goal

STD-331 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--cacert`/`--proxy-cacert`: every handshake failure is reported as SEC_E_ILLEGAL_MESSAGE, and an unknown_ca alert exits 35 where curl exits 60. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-331`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2–3 runs each) · **Area:** TLS handshake failure exit codes and text, Windows build, hand-built TLS path
- **Server (mock):** reads the ClientHello, sends one TLS record `15 03 03 00 02 <level> <description>` and closes. Other modes send `HTTP/1.1 400 …`, 64 zero bytes, or an SSLv2-style record.
- **Repro:** `curl-port -sS -o NUL --cacert root.pem https://localhost:<p>/` and `curl-port -sS -o NUL --proxy-cacert root.pem -x https://localhost:<p> http://t.invalid/`, once per server mode.
- **Expected (System32 curl 8.23.0):** fatal alert 48 (unknown_ca): `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 60. Exit 35 with: alert 42 `SEC_E_CERT_UNKNOWN (0x80090327)`, alert 49 `SEC_E_LOGON_DENIED (0x8009030c)`, alert 71 `SEC_E_ALGORITHM_MISMATCH (0x80090331)`, alert 80 `SEC_E_INTERNAL_ERROR (0x80090304)`, alert 120 `Unknown error (0x80090367) - No common application protocol…`, warning alert 112 `schannel: failed to receive handshake, SSL/TLS connection failed`, HTTP reply / zeros / SSLv2 record `SEC_E_INVALID_TOKEN (0x80090308)`, warning close_notify `SEC_I_CONTEXT_EXPIRED (0x00090317)`.
- **Actual:** every mode prints `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received…`, including alert 48 (exit 35 instead of 60). With `-k` or the system store (SslStream path) the port matches. Real-server case: a Python TLS 1.2 proxy with CERT_REQUIRED that rejects the auto-selected client certificate: `curl-port -sS --proxy-ssl-auto-client-cert --proxy-cacert root.pem -x https://localhost:<p> http://t.invalid/` exits 35 ILLEGAL_MESSAGE; curl-ref exits 60 SEC_E_UNTRUSTED_ROOT.
- **Likely location:** the hand-built TLS route that `TlsClientRouting.cs` picks for `--cacert` + revocation, and its failure mapping in `TlsFailureMessages.cs`; `SchannelSecurityStatusFailure` is used only on the SslStream path. Map received alerts and malformed records to the status Schannel reports.
- **Acceptance check:** the alert-48 repro exits 60 with the SEC_E_UNTRUSTED_ROOT line; alert 80 prints SEC_E_INTERNAL_ERROR; the HTTP-reply mode prints SEC_E_INVALID_TOKEN.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the alert-48 repro exits 60 with the SEC_E_UNTRUSTED_ROOT line; alert 80 prints SEC_E_INTERNAL_ERROR; the HTTP-reply mode prints SEC_E_INVALID_TOKEN.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd331Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the hand-built TLS client (used on the Schannel build for `--cacert`/`--proxy-cacert`) kept only an alert's description, never its level, and `TlsFailureMessages.SchannelHandBuiltHandshakeFailure` printed `SEC_E_ILLEGAL_MESSAGE` for every received alert, always exit 35; a reply that was no TLS record ended as a client-sent alert or as a closed transport.

Fix (ADR-1555): `Curl.Tls` now carries `TlsHandshakeFailure.ServerAlertWasWarning` and `ReceivedMalformedRecord` (new `TlsRecordHeader` check in both record layers before the length is read, `TlsAlertRecord.FromServer` keeps the level). `SchannelReceivedAlertStatuses` is the alert-to-line table (lower-case hex), `SchannelHandBuiltHandshakeFailure` consults it, and `SchannelHandBuiltHandshakeExitCode` gives 60 for the UNTRUSTED_ROOT line; `HandBuiltTlsProvider` uses it. TLS 1.0/1.1-ceiling lines keep ADR-0987's.

Measured (C:\Windows\System32\curl.exe 8.23.0, direct and `-x https://` with `--proxy-cacert`, C# loopback mock sending one record and closing; Curl.Console built from this tree matched the reference on every row, first line, both routes): fatal alert 48 exit 60 UNTRUSTED_ROOT; 42/43/46 CERT_UNKNOWN; 49 LOGON_DENIED; 71 ALGORITHM_MISMATCH; 80 INTERNAL_ERROR; 120 Unknown error (0x80090367); 20/30 MESSAGE_ALTERED; 21/51 DECRYPT_FAILURE; 44 CRYPT_E_REVOKED; 45 CERT_EXPIRED; 70 UNSUPPORTED_FUNCTION; the rest ILLEGAL_MESSAGE; warning close_notify SEC_I_CONTEXT_EXPIRED; other warnings "failed to receive handshake"; HTTP reply, zeros, SSLv2 record SEC_E_INVALID_TOKEN.

Tests: `FitnessStd331Tests` (table, exit codes, provider end to end for both builds), `Tls12/Tls13ClientConnectionTests` (the two flags). Measure-CodeQuality for Curl.Tls.UnitLibrary and Curl.Networking.UnitLibrary: 0 failing members.

Not measured: alerts under a TLS 1.0/1.1 ceiling; fatal alert 112; the auto-client-certificate real-server repro of the finding (needs a CERT_REQUIRED TLS server; the alert-48 path it ends in is the one fixed). Found and filed as BL-6538: an `ech_required` alert with no `--ech` ends in a null reference (pre-existing). BL-6495 (STD-340) is partly fixed: the hand-built path prints lower-case hex and names SEC_I_CONTEXT_EXPIRED; the SslStream path (`-k`, system store: `{code:X8}` in `SchannelStatusReadFailure`/`SchannelSecurityStatusFailure`, and the missing 0x00090317 name) is untouched.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: ac0a91f4 f023e440 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Hand-built Schannel TLS path now names each received alert and malformed record as curl 8.23.0 does; unknown_ca exits 60
