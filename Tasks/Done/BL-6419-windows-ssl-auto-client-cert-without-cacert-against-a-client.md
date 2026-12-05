---
id: BL-6419
title: Windows --ssl-auto-client-cert without --cacert against a client-certificate server exits 35 where curl exits 60 UNTRUSTED_ROOT
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6419 — Windows --ssl-auto-client-cert without --cacert against a client-certificate server exits 35 where curl exits 60 UNTRUSTED_ROOT

## Goal

On Windows, `curl --ssl-no-revoke --ssl-auto-client-cert https://localhost:P/` against a TLS 1.2 server that requires a client certificate gives the same exit code and text as curl 8.23.0. With no `--cacert`, the server's certificate comes from a root Windows doesn't trust.

## Context

Seen on 2026-12-05 while verifying BL-6385 (STD-250, commit 60e9119ea4) against `openssl s_server -tls1_2 -Verify 1`. C:\Windows\System32\curl.exe 8.23.0 gives exit 60 `schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`; Curl gives exit 35 `next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE ...`. BL-6386 (d754f7a298) already maps a handshake status of SEC_E_UNTRUSTED_ROOT to exit 60 (`SchannelSslConnectExitCode`). The difference here is which status the handshake ends with: Curl's path ends on the server's alert, while curl's Schannel reports the untrusted root. Start from `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SslStreamTlsProvider.cs` and the auto-client-cert route. Reproduce with a PowerShell `SslStream` server, or with openssl if it's installed. No Python.

## Acceptance criteria

- [x] The Log records the reference and Curl output for the repro, measured on this machine.
- [x] Curl's exit code and text match the reference, pinned by a Windows-only unit test in `Curl.Networking.UnitTests`.
- [x] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports 0 failing members.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9959e527 776e9efa 4fb8d122.
- 2026-12-05: Measured on this machine, curl 8.23.0 and Curl, `curl -sS --ssl-auto-client-cert [--ssl-no-revoke | --ssl-revoke-best-effort] https://localhost:PORT/` against openssl s_server -tls1_2 -Verify 1 (39120), -tls1_3 -Verify 1 (39121) and a PowerShell SslStream TLS 1.3 server that requires a client certificate and closes gracefully (39131), all with a throwaway CA the system does not trust: both print `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 60, in every combination. The divergence the task saw (exit 35 SEC_E_ILLEGAL_MESSAGE) no longer reproduces: BL-6386 (d754f7a298) mapped the handshake status. No production change was needed; a Windows-only unit test now pins the exit code and text at the provider (SslStreamTlsProviderTests.AutoClientCertificateUntrustedRoot.cs). Measure-CodeQuality for Curl.Networking.UnitLibrary is recorded under the last commit of this batch.
- 2026-12-05: Doing -> Done. Already fixed by BL-6386; pinned with a Windows-only test
