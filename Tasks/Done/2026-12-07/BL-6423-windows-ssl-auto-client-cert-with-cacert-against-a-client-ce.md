---
id: BL-6423
title: Windows --ssl-auto-client-cert with --cacert against a client-certificate server: curl refuses, Curl succeeds
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6423 — Windows --ssl-auto-client-cert with --cacert against a client-certificate server: curl refuses, Curl succeeds

## Goal

On Windows, `--ssl-auto-client-cert --cacert ca.crt` against a server that requires a client certificate fails like curl 8.23.0 does, instead of completing the handshake.

## Context

Found on 2026-12-05 while doing BL-6419. Case: `openssl s_server -Verify 1` (client certificate requested, verified against the CA) with a certificate issued by a throwaway CA; run `curl -sS --ssl-no-revoke --ssl-auto-client-cert --cacert ca.crt https://localhost:PORT/` with C:\Windows\System32\curl.exe 8.23.0 (reference) and Curl. Reference: the handshake is rejected (curl exits non-zero; re-measure the exact exit code and text with `Record-CurlExchange.ps1` or a direct run before pinning). Curl: the handshake completes and the transfer succeeds. Start from `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` and the auto-client-cert route: find what client certificate Curl offers that Schannel in curl does not, or what Schannel's selection refuses. No Python.

## Acceptance criteria

- [x] The Log records the reference and Curl output for the repro, measured on this machine.
- [x] Curl's exit code and text match the reference, pinned by a unit test in `Curl.Networking.UnitTests` (Windows-only if platform-specific).
- [x] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports 0 failing members.

## Notes

Cause: curl's Schannel build offers an automatic credential only when it chains to an authority the server's CertificateRequest names; Curl offered the first qualifying personal-store certificate whatever the server named (here a self-signed store certificate, which `openssl s_server -Verify 1` then rejected only in the reference). Fix: `AutomaticClientCertificate.IsAcceptedBy` plus `SslStreamTlsProvider.ToCertificateSelection` offering an automatically chosen certificate in the Schannel build only when its issuer or a chain issuer is named (an empty list accepts any). `--cert` and the OpenSSL build are unchanged. Not done: choosing among several store certificates by the named issuers (Schannel would pick a matching one if the first does not match); filed as a follow-up.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9959e527 fa913ced 4fb8d122.
- 2026-12-05: Measured with `openssl s_server -accept 18443 -Verify 1 -CAfile ca.pem` and the New-DifferentialPki.ps1 CA, `--ssl-no-revoke --ssl-auto-client-cert --cacert ca.pem`. Reference C:\Windows\System32\curl.exe 8.23.0: `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`, exit 56 (server: peer did not return a certificate). Curl before: exit 0, page served. Curl after: the same exit 56 and text.
- 2026-12-05: Doing -> Done. Auto client cert offered only when its issuer chain is named by the server; exit 56 matches curl 8.23.0
