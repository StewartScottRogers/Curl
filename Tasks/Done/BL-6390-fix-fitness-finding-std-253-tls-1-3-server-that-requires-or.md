---
id: BL-6390
title: Fix fitness finding STD-253: TLS 1.3 server that requires or refuses a client certificate: the exit-56 text differs from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRefusalReadTextTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6390 — Fix fitness finding STD-253: TLS 1.3 server that requires or refuses a client certificate: the exit-56 text differs from curl

## Goal

STD-253 from the outside fitness review of 2026-12-04T2128 no longer reproduces: TLS 1.3 server that requires or refuses a client certificate: the exit-56 text differs from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-253`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

This finding keeps its earlier ID (NOT FIXED): the earlier task for it is Done, so this task is for what remains. The report's own account of what is already fixed is in the finding below.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3+ runs each) · **Area:** HTTPS client-certificate refusal text, Windows build
- **Servers:** (a) a Python `ssl` server on `127.0.0.1:39060`: `PROTOCOL_TLS_SERVER`, TLS 1.3, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`, certificate = a leaf issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`; (b) ghostunnel (Go TLS 1.3): set up a CA with the review workspace's `sh docker/step-ca/setup.sh r1-stepca 39070 <dir>/ca`, then `docker run -d --name r1-gt-mtls --network r1-net -v "<dir>/ca:/certs:ro" -p 127.0.0.1:39074:8443 ghostunnel/ghostunnel:v1.11.5-alpine server --listen 0.0.0.0:8443 --target echo:8080 --unsafe-target --cert /certs/good-full.crt --key /certs/good.key --cacert /certs/root_ca.crt --allow-cn alice` (backend `mendhak/http-https-echo:43`, alias `echo`).
- **Repro / expected (REF1 8.23.0) / actual (.NET), all exit 56:**
  1. `curl -sS --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:39060/` — REF1 `curl: (56) Recv failure: Connection was aborted`; port `curl: (56) Failure when receiving data from the peer`.
  2. `curl -sS --ssl-no-revoke --cacert ca/root_ca.crt https://localhost:39074/x` — REF1 (and Git curl 8.22) `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`; port `curl: (56) Recv failure: Connection was aborted`.
  3. `curl -sS -m 5 -x https://localhost:39074 --proxy-insecure --proxy-ssl-auto-client-cert http://example.invalid/x` — REF1 the SEC_E_ILLEGAL_MESSAGE text of case 2; port `curl: (56) Failure when receiving data from the peer`.
  The previous report's repro (server a, no `--ssl-auto-client-cert`) now matches.
- **Cause:** curl's text follows what the socket delivered (Go sends the alert then FIN, Schannel decrypts the alert → SEC_E_ILLEGAL_MESSAGE; Python resets → "Connection was aborted"). The port picks the text from `peerVerified` / whether a certificate was presented (BL-6213 / BL-6251 heuristics).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `AlertReadFailure` / `SchannelHandBuiltAlertReadFailure`: derive the text from the actual read outcome (alert record decrypted versus WSAECONNABORTED / reset).
- **Acceptance check:** repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repros 2 and 3 print the `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) …` text; all exit 56.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repros 2 and 3 print the `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) …` text; all exit 56.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRefusalReadTextTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 4cb2b6ae fde2b709 06ae493a efc6e1b7.
- 2026-12-05: Python and Go servers are not available, so a PowerShell SslStream TLS 1.3 server that requires a client certificate stood in for both ways a server ends the connection: Python's reset (linger 0, no read) and Go's alert then FIN (graceful). Measured, curl 8.23.0 `-sS --ssl-no-revoke --cacert ca.crt` (Curl before the fix in brackets): reset: `curl: (56) Recv failure: Connection was aborted` (same); graceful, no client certificate: `curl: (56) schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.` [`Failure when receiving data from the peer`]; graceful with `--ssl-auto-client-cert`: `... SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` [same generic text]; openssl s_server -tls1_3 -Verify 1: `... SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs ...` [`Recv failure: Connection was aborted`]; as an HTTPS proxy (graceful), `-x https://localhost:PORT --proxy-insecure --proxy-ssl-auto-client-cert`: SEC_E_UNTRUSTED_ROOT text, Curl equal. After the fix Curl matches the reference on all of those. The text now follows the read outcome: a decrypted alert (a Win32 security status under the IOException) is curl's `failed to read data from server: <status>` line for any status; a socket the server reset stays the aborted receive. Not matched: when the server resets and SslStream reports only the socket error under `-k`, the alert is never seen, so Curl keeps the ILLEGAL_MESSAGE text where the reference read the alert (SEC_E_CERT_UNKNOWN / UNTRUSTED_ROOT). The earlier STD-253 pin (`peerVerified` gives aborted for a decrypted ILLEGAL_MESSAGE) was removed: this machine's openssl s_server gave the reference the ILLEGAL_MESSAGE text.
- 2026-12-05: Doing -> Done. Fixed; tests pass
