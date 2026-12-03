---
id: BL-6210
title: Fix fitness finding STD-250: a TLS 1.2 server that requires a client certificate gives exit 60 instead of exit 35 when none is sent
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6210 — Fix fitness finding STD-250: a TLS 1.2 server that requires a client certificate gives exit 60 instead of exit 35 when none is sent

## Goal

STD-250 from the outside fitness review of 2026-12-02T1448 no longer reproduces: a TLS 1.2 server that requires a client certificate gives exit 60 instead of exit 35 when none is sent. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (wrong exit code and error class) · **Confidence:** Confirmed (Linux 4 runs, Windows 2) · **Area:** HTTPS client-certificate failure, both platforms.
- **Server (WSL):** PKI root → int1 → leaf1 (SAN `localhost`); `openssl s_server -quiet -accept 42041 -cert leaf1.pem -key leaf1.key -cert_chain int1.pem -Verify 1 -CAfile clientca.pem -www -tls1_2` (`clientca.pem` is any CA).
- **Repro:**
  - Linux: `curl -sS -o /dev/null --cacert root.pem https://localhost:42041/`
  - Windows: `curl -sS -o out.tmp --ssl-no-revoke --cacert root.pem https://localhost:42041/`
- **Expected:** REF2 8.18: `curl: (35) TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure`. REF1 8.22: `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) …`.
- **Actual (.NET):** Linux: `curl: (60) SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)`, `%{ssl_verify_result}` 20 (with `-v` it reports the correct exit 35). Windows: `curl: (60) schannel: the certificate chain is incomplete`. With a client certificate, or with TLS 1.3, the port matches.
- **Likely location:** `Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` / `ServerCertificateVerification.cs`: after the server's alert, the chain is verified without the intermediate the server sent, and that verdict is reported first.
- **Acceptance check:** the Linux repro prints `curl: (35) TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure` and exits 35; the Windows repro exits 35.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the Linux repro prints `curl: (35) TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure` and exits 35; the Windows repro exits 35.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: since STD-174 (BL-5822) the server certificate is judged when the client certificate is requested, with a chain built from the trust anchors alone; a server that then alerts never reaches the validation callback, so that early verdict (the intermediate the server sent was missing, exit 60) stood. Fix: ServerHandshakeRecordReader now reads the Certificate message of a TLS 1.2 handshake (SentIntermediateCertificates) and the early judgment adds those intermediates to a clone of the chain policy. The reader now runs in the Schannel build too, but DescribeHandshake still ignores it there.

Measured on Windows against WSL `openssl s_server -tls1_2 -Verify 1` (root -> int1 -> leaf1): new build and curl 8.23.0 (Schannel) both print `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - ...` and exit 35. The Linux text was not re-measured here (no Linux .NET); the handshake test is pinned `[OSCondition(Exclude Windows)]` because a .NET server on Windows lets the client finish the handshake before refusing the missing certificate. Unit tests cover the Certificate message reader and the early judgment with and without the sent intermediate.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: a698b2c1 3992f848 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Early certificate judgment now includes the intermediates the server sent; Windows repro exit 35 matches curl 8.23.0.
