---
id: BL-6386
title: Fix fitness finding STD-282: a server alert that Schannel reports as SEC_E_UNTRUSTED_ROOT during the handshake gives exit 35; curl gives exit 60
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6386 — Fix fitness finding STD-282: a server alert that Schannel reports as SEC_E_UNTRUSTED_ROOT during the handshake gives exit 35; curl gives exit 60

## Goal

STD-282 from the outside fitness review of 2026-12-04T2128 no longer reproduces: a server alert that Schannel reports as SEC_E_UNTRUSTED_ROOT during the handshake gives exit 35; curl gives exit 60. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-282`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (wrong exit-code class: a handshake failure is reported where curl reports a peer-verification failure) · **Confidence:** Confirmed (3 runs) · **Area:** HTTPS handshake error mapping, Windows build
- **Server:** a Python `ssl` server on `127.0.0.1:39061`: `PROTOCOL_TLS_SERVER`, `maximum_version=TLSv1_2`, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`, certificate = a leaf issued by the self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP and no AIA. With `--ssl-auto-client-cert` Schannel presents a certificate from the user store; the server rejects it with the `unknown_ca` alert, which Schannel reports as SEC_E_UNTRUSTED_ROOT.
- **Repro:** `curl -sS --ssl-no-revoke --ssl-auto-client-cert -k https://localhost:39061/` (same with `--cacert root.pem` instead of `-k`)
- **Expected (REF1 8.23.0; Git curl 8.22 the same):** `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` plus the exit-60 help text, exit 60 — even under `-k`.
- **Actual (.NET Windows):** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 35.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SchannelSslConnectError`, which formats every non-ILLEGAL_MESSAGE status as `next InitializeSecurityContext failed: …` with exit 35. curl's `schannel_connect_step2` maps a handshake status of SEC_E_UNTRUSTED_ROOT to `failf("schannel: %s")` and CURLE_PEER_FAILED_VERIFICATION (60); check SEC_E_WRONG_PRINCIPAL and SEC_E_CERT_EXPIRED the same way.
- **Acceptance check:** the repro prints `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` and exits 60.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` and exits 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/SchannelUntrustedRootHandshakeMappingTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: SchannelSslConnectError named every status but ILLEGAL_MESSAGE as the InitializeSecurityContext line and the provider always gave exit 35. curl 8.23.0's schannel_error (lib/vtls/schannel.c, read from the 8.23.0 tag) maps SEC_E_UNTRUSTED_ROOT to 'schannel: %s' and SEC_E_WRONG_PRINCIPAL to 'schannel: SNI or certificate check failed: %s', both CURLE_PEER_FAILED_VERIFICATION; SEC_E_CERT_EXPIRED has no case, so it stays exit 35 (default). New TlsFailureMessages.SchannelSslConnectExitCode drives the exit code in SslStreamTlsProvider.FailHandshake.

Measured on Windows against openssl s_server -tls1_2 -Verify 1 -verify_return_error with --ssl-no-revoke --ssl-auto-client-cert -k: Curl 'curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.' plus the exit-60 help text; with --cacert root.pem the same. The reference curl 8.23.0 picked a different certificate from this machine's store and got ILLEGAL_MESSAGE exit 35 from the openssl server, so it could not show the Python server's unknown_ca case locally; the text and exit code are pinned from curl's source.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 122e32a6 9b5da981 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. A Schannel UNTRUSTED_ROOT or WRONG_PRINCIPAL handshake status now gives exit 60 with curl's text
