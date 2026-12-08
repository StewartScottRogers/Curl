---
id: BL-6494
title: Finish fitness finding STD-253: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/Std192ClientCertificateRefusalTests.cs, Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRefusalReadTextTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsClientCertificateRequiredReceiveTextTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsAutoClientCertificateInsecureRefusalTextTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6494 — Finish fitness finding STD-253: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl

## Goal

the remaining part of STD-253 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-253`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This finding was filed before from report 2026-12-05T1410 and is only partly fixed; the remaining part is below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 of 3 runs) · **Area:** TLS error text, Windows build
- **What is fixed:** the `--ssl-no-revoke -k` form now matches.
- **What remains:** a Python TLS 1.3 server with `CERT_REQUIRED` (trusting a CA that did not issue the offered certificate).
- **Repro:** `curl-port -sS -o NUL --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:<p>/`
- **Expected (System32 curl 8.23.0):** `curl: (56) Recv failure: Connection was aborted`
- **Actual:** `curl: (56) schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
- **Likely location:** the read-failure mapping in `TlsFailureMessages.cs` for a connection aborted after a certificate_required alert on the SslStream path.
- **Acceptance check:** the repro prints `curl: (56) Recv failure: Connection was aborted`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (56) Recv failure: Connection was aborted`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: it was a race, and only the native (AOT) build lost it. Verifying the server, curl 8.23.0 reads late, after it has judged the chain and sent its request, so a reset that follows the refusal alert has already discarded the alert, and curl prints the aborted receive. Curl sends its request with its final flight, so a Python-like server closes with that request unread, and the close is a reset. The native build reads quickly enough to decrypt the alert before the reset arrives, and it printed the alert's status, `SEC_E_UNTRUSTED_ROOT` (`unknown_ca`). The Debug build is slower, loses the race, and already matched. Separately, when the reset reached SslStream first and a certificate had been presented to a verified server, `AlertReadFailure` returned null, so the platform's `Recv failure: Connection was reset` was printed (`preview` 3 of 20 and 1 of 30).
- Fix: after a decrypted alert, `SslStreamConnection` reads the transport once more with `ConnectionStream.EndsInResetAsync`. It does this only on the Schannel build, with the server verified, a certificate requested, no plaintext read yet and no TLS tunnel (`TlsFailureMessages.AlertIsLostToAFollowingReset`). It waits up to 250 ms on the injected `TimeProvider`. A reset or abort gives `Recv failure: Connection was aborted`; a graceful end or a timeout keeps the status text. A socket end after a certificate request is now the aborted receive whether or not a certificate was presented, so `AlertReadFailure`'s `peerVerified` parameter was dropped. ADR-1558 records the decision. The tests that pinned the old null or verified-only behaviour were updated: `Std192ClientCertificateRefusalTests`, `ClientCertificateRefusalReadTextTests`, `TlsClientCertificateRequiredReceiveTextTests` and `TlsAutoClientCertificateInsecureRefusalTextTests`.
- Measured on this machine, 2026-12-07. The reference was System32 curl 8.23.0 (Schannel). The server was Git's `openssl s_server -tls1_3 -Verify 1 -verify_return_error -no_ca_names` with an OpenSSL 3.5.9 PKI, plus C# file-based relays in front of it. The user store held qualifying certificates with no EKU, none issued by the trusted root. The repro was `-sS -o NUL --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert`.
  - s_server directly: curl and Curl (before and after the fix) both print the `SEC_E_UNTRUSTED_ROOT` read text.
  - Hard-reset relay (`Socket.Close(0)` as the server closes; stands in for the Python server): before the fix, `preview` printed the status 17/20 and `Connection was reset` 3/20. The fixed native build printed `curl: (56) Recv failure: Connection was aborted` 20/20. curl itself gets `(55) Send failure: Connection was reset` there, because the reset beats its late write.
  - Graceful relay that closes right after the server: curl prints aborted 30/30, the same at 10 and 30 ms delay; at 100 ms it prints the status. The fixed native build still prints the status here. Its request was already taken, so no reset ever comes for it to see. That shape differs only when the server takes Curl's early request.
- Not measured: the Python server itself (no Python, by rule). The hard-reset relay is the stand-in: I believe the Python server's close is a reset for Curl because OpenSSL leaves the request record unread without read-ahead, but that was reasoned, not measured. Also not measured: Linux and macOS (the probe runs only on the Schannel build), and links slower than loopback.
- Verified: `dotnet build Curl.slnx -warnaserror` clean; `Curl.Networking.UnitTests` fast tests 5542 passed, 0 failed; `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports 0 failing members.
- BL-6538 (`ech_required` null reference) was not touched. It is on the hand-built route (`HandBuiltTlsProvider.ReportEchRejection`), not this SslStream read path.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 9b67970e 56ffd088 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. A verified Schannel read whose refusal alert is followed by a reset prints Recv failure: Connection was aborted, as curl 8.23.0 does (20/20 against a resetting stand-in)
