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
completed: 2026-12-03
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

- [x] Notes record curl's `%{ssl_verify_result}` for this server in WSL, with and without `--cacert`, against the curl in WSL or a curl 8.23.0 OpenSSL build.
- [x] `ClientCertificateAlertVerifyResultTests` pins Curl's value for each measured case, through the `ClientCertificateRefusingServerStream` fake that BL-6268 added.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests`. `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows every member that was changed within the gates.

## Notes
Measured in WSL Ubuntu with curl 8.18.0 (OpenSSL 3.5.5) against `openssl s_server -quiet -tls1_2 -Verify 1
-CAfile root.pem -cert_chain int1.pem -www` (root -> int1 -> leaf, SAN localhost), `curl -sS -o /dev/null -w
"vr=%{ssl_verify_result} code=%{exitcode}"`: with `--cacert root.pem`, without it (root untrusted) and with `-k`,
all three give `curl: (35) ... alert handshake failure`, exit 35, `ssl_verify_result` 1. Without a client-certificate
request the same untrusted chain gives exit 60 / 20 (and 0 / 20 under -k), so the request is what changes it.

Before the fix Curl (linux, OpenSSL build) gave: with the CA file 0, exit 35; without it 20 and exit 60; with -k 20.
The cause: the certificate is judged early, when the client certificate is requested (STD-174, BL-5822), and its
result stood when the server then ended the handshake with the alert.

Fix: `SslStreamTlsProvider.JudgeFailedHandshake` takes whether a client certificate was requested and whether the
validation callback ran; in the OpenSSL build a handshake that failed in between reports verify result 1 and drops
the early refusal, so the exit is the connect error 35 as curl's. The Schannel build is unchanged (prints 0).
`ClientCertificateAlertVerifyResultTests` pins the three cases for the OpenSSL build and nothing reported for the
Schannel build, through `ClientCertificateRefusingServerStream`. Run on Windows and in WSL (SDK 10.0.404).

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e11e35d6 c117d3ab 989de885.
- 2026-12-03: Doing -> Done. OpenSSL build reports verify result 1 and exit 35 when the server ends the handshake with a client-certificate alert, as curl 8.18.0 does
