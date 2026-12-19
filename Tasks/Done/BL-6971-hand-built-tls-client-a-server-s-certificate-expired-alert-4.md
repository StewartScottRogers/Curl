---
id: BL-6971
title: Hand-built TLS client: a server's certificate_expired alert (45) ends with exit 60 as curl 8.24.0's OpenSSL build does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6971 — Hand-built TLS client: a server's certificate_expired alert (45) ends with exit 60 as curl 8.24.0's OpenSSL build does

## Goal

When a TLS server answers the handshake with a `certificate_expired` alert (45), Curl's OpenSSL build (the hand-built TLS client, used on Linux and macOS) ends with the exit code and message curl 8.24.0's OpenSSL build gives.

## Context

Found by BL-6911 (2026-12-19) while measuring curl 8.24.0 (`curlimages/curl:8.24.0`, OpenSSL 3.5.10): for a server's `certificate_expired` alert curl 8.24.0 returns exit 60, `SSL certificate verification failed`, while the hand-built client returns exit 35. Measure the exact stderr and `-v` lines again with the Docker image before pinning text (ADR-1672 covers the traced handshake's other failure wording). Check whether the other certificate alerts (42 bad_certificate, 43 unsupported_certificate, 44 certificate_revoked, 46 certificate_unknown, 48 unknown_ca) also map to exit 60 in curl 8.24.0, and match each. The Schannel build is unchanged unless measured otherwise. Reach the OpenSSL branch on Windows through the existing `OpenSslBuild` / `SchannelBuild` seams.

## Acceptance criteria

- [x] Notes record curl 8.24.0's measured exit code, stderr and `-v` lines for alert 45 and each other certificate alert checked.
- [x] Curl's OpenSSL build gives the same exit code and message for each; focused unit tests in `Curl.Networking.UnitTests` (or `Curl.Tls.UnitTests`) pin them, both builds tested through the seams.
- [x] `Measure-CodeQuality.ps1 -Library` passes for every changed library; build and fast tests are green.

## Notes

- Measured with curlimages/curl:8.24.0 (OpenSSL 3.5.10), a loopback mock answering the ClientHello with the fatal alert record `15 03 03 00 02 02 NN`: alert 45 gives exit 60, stderr `curl: (60) SSL certificate verification failed` plus the `More details here` block; `-v` ends `TLSv1.3 (IN), TLS alert, certificate expired (557):` then `* SSL certificate verification failed`, no `TLS connect error` line. Alerts 42, 43, 44, 46 and 48 stay exit 35: `TLS connect error: error:0A000412/413/414/416/418:SSL routines::ssl/tls alert bad certificate / unsupported certificate / certificate revoked / certificate unknown, tlsv1 alert unknown ca`, each traced as `TLS alert, <name> (5NN)` then the `TLS connect error` line.
- Fix: `TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode` and the message in `OpenSslHandBuiltHandshakeFailure`, used by `HandBuiltTlsProvider`. Schannel build unchanged (pinned by a test). ADR-1673.
- Tests: `HandBuiltTlsProviderTests.CertificateExpiredAlert.cs`, `TlsFailureMessagesTests.HandBuilt.cs` (Curl.Networking.UnitTests: 5978 passed). Measure-CodeQuality Curl.Networking.UnitLibrary: 0 failing members.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: ac5c9a34 cc686d7a e9a3f0ad.
- 2026-12-19: Doing -> Done. OpenSSL build maps a server's certificate_expired alert to exit 60 as curl 8.24.0; ADR-1673
