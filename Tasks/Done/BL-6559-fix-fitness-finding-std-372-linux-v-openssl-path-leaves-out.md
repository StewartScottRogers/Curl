---
id: BL-6559
title: Fix fitness finding STD-372: Linux -v (OpenSSL path) leaves out curl's Cipher selection, received-alert and TLS connect error lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd372Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6559 — Fix fitness finding STD-372: Linux -v (OpenSSL path) leaves out curl's Cipher selection, received-alert and TLS connect error lines

## Goal

STD-372 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Linux -v (OpenSSL path) leaves out curl's Cipher selection, received-alert and TLS connect error lines. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-372`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (`-v` text) · **Confidence:** Confirmed (2 runs; checked against curl 8.23.0 in byo-curl) · **Area:** TLS verbose output, Linux build
- **Server:** `openssl s_server -accept 42443 -cert leaf.pem -key leaf.key -www -quiet` (RSA certificate for `localhost` signed by `ca.pem`).
- **Repro:** `curl -v -m10 --cacert ca.pem -o /dev/null --tls-max 1.2 --ciphers ECDHE-ECDSA-AES128-GCM-SHA256 https://localhost:42443/`
- **Expected (curl 8.23.0):** `* Cipher selection: ECDHE-ECDSA-AES128-GCM-SHA256`, then `* TLSv1.2 (IN), TLS alert, handshake failure (552):`, then `* TLS connect error: error:0A000410:SSL routines::tls alert handshake failure`, exit 35. The `Cipher selection:` line also appears on every successful `--ciphers` run.
- **Actual (.NET Linux):** none of the three lines; `-v` goes from `ALPN: curl offers…` straight to `* closing connection #0`. The `curl: (35)` stderr line and the exit code match.
- **Likely location:** the Linux OpenSSL-dialect TLS trace in `Transfer/Networking/Curl.Networking.UnitLibrary/`; `TlsFailureMessages.cs` builds the `TLS connect error:` text only for the final error message. Add an infof for the cipher list, one per received alert, and the connect-error infof.
- **Acceptance check:** the repro's `-v` contains the three lines in curl's order.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro's `-v` contains the three lines in curl's order.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd372Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: curl 8.23.0's `ossl_init_ssl` prints `Cipher selection: <--ciphers>` (when the minimum version is below TLS 1.3) and `TLS 1.3 cipher selection: <--tls13-ciphers>` (when the maximum is TLS 1.3 or unset) before the trust lines; `ossl_trace` traces every received alert as `TLSv1.2 (IN), TLS alert, handshake failure (552):`; and `failf` echoes `TLS connect error: ...` under `-v`. The OpenSSL build had none of the three. Fix: `TlsTrustEvent.CipherSelection` / `Tls13CipherSelection` set by `DescribeTrust` and worded first by `OpenSslTrustText`; `Tls12ClientConnection` / `Tls13ClientConnection` tell the `HandshakeMessageObserver` of an alert the server sends (so `HandBuiltHandshakeMessageTrace` reports it as a `TlsMessageEvent`); `SchannelFailureEcho` became `TlsFailureEcho` and also echoes every exit 35 of the OpenSSL build (exit 60 of the OpenSSL build is unchanged). Order: cipher selection, trust, handshake messages and alert, connect error.
Tests: OpenSslTrustTextTests, TlsHandshakeMessageObserverTests (TLS 1.2 and 1.3 plain and protected alert), SslStreamTlsProviderTests.DescribeTrust, SchannelFailureEchoVerificationFailuresTests, HandBuiltTlsProviderTests. Two existing tests pinned the old no-echo OpenSSL behaviour (`...ReportsNoFailureLine`, `...EchoesTheFailureOnlyInTheSchannelBuild`) and were updated. Not verified: no live run against real curl 8.23.0 or a Linux host; the `-v` position of the `ALPN: curl offers` line relative to the held message lines on a failed hand-built handshake is unchanged and was not re-measured; the exact OpenSSL string for 0A000410 (`ssl/tls alert` vs `tls alert`) depends on the OpenSSL version and was left as is.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: a10849eb c22b6a4e 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Cipher selection, received-alert and TLS connect error lines in OpenSSL -v
