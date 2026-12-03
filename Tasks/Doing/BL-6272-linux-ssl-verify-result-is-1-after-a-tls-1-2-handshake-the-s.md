---
id: BL-6272
title: Linux: %{ssl_verify_result} is 1 after a TLS 1.2 handshake the server ends with a client-certificate alert, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ServerCertificateVerification.ClientCertificateRequest.cs, Curl.Networking.UnitTests/ClientCertificateAlertVerifyResultTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6272 — Linux: %{ssl_verify_result} is 1 after a TLS 1.2 handshake the server ends with a client-certificate alert, as curl does

## Goal

On Linux and macOS, `%{ssl_verify_result}` after a TLS 1.2 handshake that the server ends with a
client-certificate alert (exit 35) reports what curl's OpenSSL build reports, not 0.

## Context

BL-6268 (commit `a4d75f7c8b`) measured this in WSL Ubuntu against
`openssl s_server -tls1_2 -Verify 1 -cert_chain int1.pem`, with the chain root → int1 → leaf1:

- Both Curl's linux-x64 build and curl 8.18.0 (OpenSSL) exit 35 with `...alert handshake failure`.
- curl's `%{ssl_verify_result}` is `1`, and Curl's is `0`.

curl's OpenSSL backend reports `SSL_get_verify_result()`. Its `X509_V_ERR_UNSPECIFIED` (1) is
what OpenSSL leaves when the handshake aborts before verification completes. See
`lib/vtls/openssl.c` at `curl-8_23_0`, where `ssl_verify_result` is set.

Re-measure first. The value may depend on whether `--cacert` names the root, so pin each case
measured. The Windows (Schannel) answer is out of scope unless it also differs.

## Acceptance criteria

- [ ] Notes record curl's `%{ssl_verify_result}` for this server in WSL, with and without `--cacert`, against the curl in WSL or a curl 8.23.0 OpenSSL build.
- [ ] `ClientCertificateAlertVerifyResultTests` pins Curl's value for each measured case, through the `ClientCertificateRefusingServerStream` fake that BL-6268 added.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests`. `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows every member that was changed within the gates.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e11e35d6 c117d3ab 989de885.
