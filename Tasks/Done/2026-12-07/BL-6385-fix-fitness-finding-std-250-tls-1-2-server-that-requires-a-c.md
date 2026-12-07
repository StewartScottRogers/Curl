---
id: BL-6385
title: Fix fitness finding STD-250: TLS 1.2 server that requires a client certificate, none sent, with revocation checking on: exit 60 "revocation status is unknown" instead of exit 35
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRefusalBeforeRevocationVerdictTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6385 — Fix fitness finding STD-250: TLS 1.2 server that requires a client certificate, none sent, with revocation checking on: exit 60 "revocation status is unknown" instead of exit 35

## Goal

STD-250 from the outside fitness review of 2026-12-04T2128 no longer reproduces: TLS 1.2 server that requires a client certificate, none sent, with revocation checking on: exit 60 "revocation status is unknown" instead of exit 35. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-250`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

This finding keeps its earlier ID (PARTLY FIXED): the earlier task for it is Done, so this task is for what remains. The report's own account of what is already fixed is in the finding below.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (direct 3 runs, proxy 2 runs) · **Area:** HTTPS and HTTPS-proxy client-certificate failure, Windows build
- **Status:** the previous report's case now matches when revocation checking is off (`--ssl-no-revoke` / `--proxy-insecure`); it still fails with the default revocation check, direct and through an HTTPS proxy.
- **Server:** a Python `ssl` server on `127.0.0.1:39061`: `PROTOCOL_TLS_SERVER`, `maximum_version=TLSv1_2`, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`; certificate: leaf issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP and no AIA.
- **Repro:** `curl -sS --cacert root.pem https://localhost:39061/` and `curl -sS -x https://localhost:39061 --proxy-cacert root.pem http://target.invalid/`
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0), both:** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`, exit 35 (the server's alert ends the handshake before curl judges anything).
- **Actual (.NET Windows), both:** `curl: (60) schannel: the revocation status is unknown` plus the exit-60 help text, exit 60. With `--ssl-no-revoke` (direct) or `--proxy-insecure` (proxy) the port matches REF1.
- **Likely location:** the early server-certificate verdict taken when the client certificate is requested (BL-5822 / STD-174, extended by BL-6210) in `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` and `ServerCertificateVerification.cs` / `ServerCertificateVerification.ChainErrors.cs`. That verdict includes the revocation result and wins even though the server then alerts. For the Schannel build a pre-alert revocation or chain verdict must not win over the handshake alert.
- **Acceptance check:** both repros exit 35 with the SEC_E_ILLEGAL_MESSAGE text above; with a client certificate the server accepts and an unreachable revocation source, the default check still exits 60 "the revocation status is unknown".

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros exit 35 with the SEC_E_ILLEGAL_MESSAGE text above; with a client certificate the server accepts and an unreachable revocation source, the default check still exits 60 "the revocation status is unknown".
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRefusalBeforeRevocationVerdictTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: with --cacert (and revocation checking on, which routes the connection to the hand-built client, TlsClientRouting) curl's Schannel build validates the server certificate once the handshake is over; Curl judged it inside the handshake, so the verdict (here an unknown revocation status) beat the server's alert. Measured with curl 8.23.0 against openssl s_server -tls1_2 -Verify 1: with --cacert an untrusted root, an unknown revocation status and --ssl-no-revoke all give exit 35 SEC_E_ILLEGAL_MESSAGE; without --cacert Schannel judges inside the handshake and exit 60 stands (STD-174 unchanged).

Fix: ServerCertificateVerification.JudgesCertificateAfterHandshake (Schannel build with --cacert or --proxy-cacert). HandBuiltCertificateVerifier.DefersRejectionUntilHandshakeEnds accepts the certificate inside the handshake and keeps the rejection; HandBuiltTlsProvider refuses it once the handshake completes (a handshake the server ends with an alert is exit 35). SslStreamTlsProvider (the --ssl-no-revoke route) does the same through its validation callback.

Repro, reference curl 8.23.0 vs Curl.Console, all four identical: --cacert root.pem https://localhost:39062/ and -x https://localhost:39062 --proxy-cacert root.pem http://target.invalid/ and --cacert other.pem and --ssl-no-revoke --cacert root.pem: 'curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.' exit 35. Counter-case: a server that accepts the client certificate with an unreachable revocation source gives Curl 'curl: (60) schannel: the revocation status is unknown'; the reference could not complete that handshake here (SEC_E_ALGORITHM_MISMATCH with the openssl-made PFX), and a unit test pins the SslStream route on Windows.

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 15e4ceb1 99245e1a 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. With --cacert the Schannel build judges the certificate after the handshake: a server alert is exit 35 again, direct and through an HTTPS proxy
