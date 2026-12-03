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
completed:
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

- [ ] The cause is recorded in Notes, with what was measured in WSL against the linux-x64 build.
- [ ] The test passes on Linux and macOS in CI, either through a product fix or a corrected test that still pins exit 35 against a server that sends the alert.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests` on Windows.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 896cb5ef cdcc7cd0 347fe39e.
