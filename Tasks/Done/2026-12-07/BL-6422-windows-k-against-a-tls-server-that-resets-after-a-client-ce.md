---
id: BL-6422
title: Windows -k against a TLS server that resets after a client-certificate refusal: read text says SEC_E_ILLEGAL_MESSAGE where curl reads the server's alert status
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6422 — Windows -k against a TLS server that resets after a client-certificate refusal: read text says SEC_E_ILLEGAL_MESSAGE where curl reads the server's alert status

## Goal

On Windows, with -k, a TLS 1.3 server that refuses the client certificate and then resets the socket gives the same exit-56 text as curl 8.23.0: the status of the alert the server sent, not SEC_E_ILLEGAL_MESSAGE.

## Context

Found on 2026-12-05 while doing BL-6390 (700f8e3149). Case: a TLS 1.3 server that requires a client certificate, the client has none the server accepts, the server sends its alert and then resets the connection (linger 0). Run `curl -sS -k --ssl-no-revoke --ssl-auto-client-cert https://localhost:PORT/` with C:\Windows\System32\curl.exe 8.23.0 (reference) and Curl. Reference output: `curl: (56) schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.` (or the ...SEC_E_UNTRUSTED_ROOT (0x80090325) ... text when a client certificate was presented). Curl output: `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.` Cause: after BL-6390, when the server resets, SslStream reports only the socket error under -k, so the alert is never seen and Curl keeps the ILLEGAL_MESSAGE text. Start from `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs` (`AlertReadFailure`). Reproduce with a PowerShell SslStream TLS 1.3 server (client-certificate required, reset after the refusal) or `openssl s_server -tls1_3 -Verify 1`. No Python. Re-measure the reference before pinning text.

## Acceptance criteria

- [x] The Log records the reference and Curl output for the repro, measured on this machine.
- [x] Curl's exit code and text match the reference, pinned by a unit test in `Curl.Networking.UnitTests` (Windows-only if the text is Windows-only).
- [x] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports 0 failing members.

## Notes

Cause: after BL-6390 the socket the server resets after refusing reaches the read as a socket abort with no alert, so the -k text stayed SEC_E_ILLEGAL_MESSAGE. Fix in `TlsFailureMessages.SchannelAlertReadFailure`: unverified (-k), outside a TLS tunnel, socket ended after a client-certificate refusal -> the alert's status as curl prints it, SEC_E_UNTRUSTED_ROOT when a client certificate was presented, SEC_E_CERT_UNKNOWN when none was (hard-coded texts, platform neutral). The verified and tunnel cases stay "Recv failure: Connection was aborted". STD-192, BL-6251 and BL-6213 tests that pinned ILLEGAL_MESSAGE for this case now pin the measured status texts. A graceful alert (openssl s_server -tls1_3 -Verify 1) already matched through the status path.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9959e527 19237229 4fb8d122.
- 2026-12-05: Measured on this machine (PowerShell SslStream TLS 1.3 server, client certificate required, validation callback refuses, socket closed with linger 0), `-sS -k --ssl-no-revoke`: reference C:\Windows\System32\curl.exe 8.23.0 without a certificate: `curl: (56) schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.` exit 56; with `--ssl-auto-client-cert`: `...SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` exit 56. Curl before the fix: SEC_E_ILLEGAL_MESSAGE in both, exit 56. Curl after the fix: identical to the reference in both, exit 56.
- 2026-12-05: Doing -> Done. Unverified -k read after a client-certificate refusal reset prints the alert status (CERT_UNKNOWN or UNTRUSTED_ROOT) as curl 8.23.0
