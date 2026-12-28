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
completed:
---
# BL-7559 — Find why the loopback TLS client-certificate test once failed its handshake on Windows

## Goal

The one failure of `ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked` (True,True) on GitHub's Windows runner is explained and cannot recur.

## Context

CI run 52334310114, attempt 1, job 161861094215 (2026-12-28): failed after 199 ms with "schannel: failed to receive handshake, SSL/TLS connection failed", expected Ok, actual SslConnectError; 8199 other tests passed and attempt 2 passed. The log holds no inner exception and the server task's fault is not reported, so the cause is unknown. Unproven idea: parallel tests import the same client PKCS#12 and one deletes the Windows key another is using. No certificate store may be changed; no retry, no longer limit.

## Acceptance criteria

- [ ] A failing handshake in this test reports the server side's exception and the client's inner exception.
- [ ] The cause is shown by a reproduction and removed deterministically, or the notes say what was tried and could not reproduce it.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 80f526a9 41e5ea48.
