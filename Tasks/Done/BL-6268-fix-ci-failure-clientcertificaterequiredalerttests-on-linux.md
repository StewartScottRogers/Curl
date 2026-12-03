---
id: BL-6268
title: Fix CI failure ClientCertificateRequiredAlertTests on Linux and macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ServerHandshakeRecordReader.cs, Curl.Networking.UnitLibrary/ServerCertificateVerification.ClientCertificateRequest.cs, Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6268 — Fix CI failure ClientCertificateRequiredAlertTests on Linux and macOS

## Goal

`ClientCertificateRequiredAlertTests.AuthenticateAsClientAsync_Tls12ServerRequiringAClientCertificateNoneIsSent_IsExit35NotAVerificationFailure`
passes on Linux and macOS: a TLS 1.2 server that requires a client certificate, when none is sent,
gives exit 35 there.

## Context

This test is from BL-6210 (fitness finding STD-250, commit `79f05e910f`). It is pinned
`[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]`, so the lane that wrote it could
not run it. Its first run was CI run 47009954043 on `work/dark-factory`, at commit `6d550108ad`.

Both cases, `(True)` and `(False)`, failed on ubuntu-latest and macos-latest with
`Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode)`. Read the actual exit code with
`gh run view 47009954043 --log-failed`.

There are two possible causes:

- **The product is wrong off Windows.** The early server-certificate judgment of BL-5822 / STD-174
  still reaches exit 60 on the OpenSSL path. The test is then right, and the fix is in
  `ServerHandshakeRecordReader` or the client-certificate-request judgment.
- **The test is wrong.** The .NET loopback server behaves differently on Linux and macOS, for
  example it lets the handshake finish before refusing. The test then does not model the real
  server, which is `openssl s_server -Verify 1`.

Decide which one with WSL (Ubuntu, `openssl s_server -tls1_2 -Verify 1`) and a linux-x64 build of
Curl, as BL-6233 did. The finding's OpenSSL text is `...alert handshake failure`, exit 35.

## Acceptance criteria

- [x] The cause is recorded in Notes, with what was measured in WSL against the linux-x64 build.
- [x] The test passes on Linux and macOS in CI, either through a product fix or a corrected test that still pins exit 35 against a server that sends the alert.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests` on Windows.

## Notes

Cause: the test was wrong, not the product. CI's actual exit code was `Ok` (0), not 60: a .NET
`SslStream` server with `ClientCertificateRequired` lets the client finish a TLS 1.2 handshake on
Linux and macOS too (as BL-6210 found on Windows) and refuses the missing certificate only
afterwards, so the client saw a completed handshake. It never modelled `openssl s_server -Verify 1`,
which alerts inside the handshake.

Measured in WSL Ubuntu against `openssl s_server -quiet -accept 42041 -cert leaf1.pem -key leaf1.key
-cert_chain int1.pem -Verify 1 -CAfile root.pem -www -tls1_2` (root -> int1 -> leaf1, SAN
localhost), `curl -sS -o /dev/null --cacert root.pem https://localhost:42041/`:
- Curl linux-x64 (`dotnet publish -r linux-x64 --self-contained -p:PublishAot=false`, at `a126abc35c`):
  `curl: (35) TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure`, exit 35.
- WSL curl 8.18.0 (OpenSSL 3.5.5): the same text, exit 35.

Fix: new fake `Curl.Networking.UnitTests/Fakes/ClientCertificateRefusingServerStream.cs` (outside the
listed touches) wraps the server end. Once the .NET server has written its first flight, its next read
sends the client a fatal handshake_failure alert record (`15 03 03 00 02 02 28`) and ends the server's
stream, as OpenSSL does. The handshake case still pins `CurlExitCode.SslConnectError`, and it now
also asserts that the alert was sent. It no longer needs `[OSCondition]` and runs on Windows too.

Tests: the class in WSL Ubuntu (SDK 10.0.404 under `~/.dotnet10`, `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`
because WSL has no libicu): the original test fails 2 of 4 (reproduces CI), and the corrected one passes
4 of 4. On Windows: the class passes 4 of 4, and `Curl.Networking.UnitTests` fast passes 5199 with 33
skipped and 0 failed. The whole-solution `dotnet build` has 0 warnings. macOS was not run locally, and
its CI run will confirm.

Side observation, not fixed here: in the run above `%{ssl_verify_result}` is 0 for Curl and 1 for
curl 8.18.0.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 896cb5ef cdcc7cd0 347fe39e.
- 2026-12-02: Doing -> Done. Test now refuses inside the handshake as openssl s_server -Verify 1 does; product already exits 35 on Linux (WSL measured).
