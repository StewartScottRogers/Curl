---
id: BL-7559
title: Find why the loopback TLS client-certificate test once failed its handshake on Windows
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.ServerRequestedClientCertificate.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7559 — Find why the loopback TLS client-certificate test once failed its handshake on Windows

## Goal

The one failure of `ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked` (True,True) on GitHub's Windows runner is explained and cannot recur.

## Context

CI run 52334310114, attempt 1, job 161861094215 (2026-12-28): failed after 199 ms with "schannel: failed to receive handshake, SSL/TLS connection failed", expected Ok, actual SslConnectError; 8199 other tests passed and attempt 2 passed. The log holds no inner exception and the server task's fault is not reported, so the cause is unknown. Unproven idea: parallel tests import the same client PKCS#12 and one deletes the Windows key another is using. No certificate store may be changed; no retry, no longer limit.

## Acceptance criteria

- [x] A failing handshake in this test reports the server side's exception and the client's inner exception.
- [x] The cause is shown by a reproduction and removed deterministically, or the notes say what was tried and could not reproduce it.

## Notes

- Cause not found: the failure did not reproduce. Temporary loop (not committed), 16 workers x 200 rounds under Invoke-HeavyCommand: 0 failures of 3200 handshakes with the one shared client certificate, 0 of 3200 with a new in-memory certificate per round.
- The idea of a shared Windows key is not supported: two imports of one PKCS#12 file with UserKeySet got different CNG key names. The certificates were therefore left shared.
- Still open as a possibility, unproven: SslStream's process-wide credential cache, which the shared thumbprint could reach.
- The next failure prints the server task's exception and every exception either side threw on the test's flow (inner ones included). Shown with a temporary server-side throw: both appeared.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 80f526a9 41e5ea48.
- 2026-12-28: Doing -> Done. CI run 52369837824 passed
