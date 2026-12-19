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
completed:
---
# BL-6971 — Hand-built TLS client: a server's certificate_expired alert (45) ends with exit 60 as curl 8.24.0's OpenSSL build does

## Goal

When a TLS server answers the handshake with a `certificate_expired` alert (45), Curl's OpenSSL build (the hand-built TLS client, used on Linux and macOS) ends with the exit code and message curl 8.24.0's OpenSSL build gives.

## Context

Found by BL-6911 (2026-12-19) while measuring curl 8.24.0 (`curlimages/curl:8.24.0`, OpenSSL 3.5.10): for a server's `certificate_expired` alert curl 8.24.0 returns exit 60, `SSL certificate verification failed`, while the hand-built client returns exit 35. Measure the exact stderr and `-v` lines again with the Docker image before pinning text (ADR-1672 covers the traced handshake's other failure wording). Check whether the other certificate alerts (42 bad_certificate, 43 unsupported_certificate, 44 certificate_revoked, 46 certificate_unknown, 48 unknown_ca) also map to exit 60 in curl 8.24.0, and match each. The Schannel build is unchanged unless measured otherwise. Reach the OpenSSL branch on Windows through the existing `OpenSslBuild` / `SchannelBuild` seams.

## Acceptance criteria

- [ ] Notes record curl 8.24.0's measured exit code, stderr and `-v` lines for alert 45 and each other certificate alert checked.
- [ ] Curl's OpenSSL build gives the same exit code and message for each; focused unit tests in `Curl.Networking.UnitTests` (or `Curl.Tls.UnitTests`) pin them, both builds tested through the seams.
- [ ] `Measure-CodeQuality.ps1 -Library` passes for every changed library; build and fast tests are green.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: ac5c9a34 cc686d7a e9a3f0ad.
