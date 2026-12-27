---
id: BL-7347
title: End an HTTP/3 handshake with a very long certificate chain as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7347 — End an HTTP/3 handshake with a very long certificate chain as curl does

## Goal

Over HTTP/3 a server whose certificate chain is longer than curl 8.24.0 takes ends as it does in curl.

## Context

Measured by session lane 3 on 2026-12-24 during BL-7327 with `-k --http3-only` against nginx on the same computer, whose chain repeats one certificate. curl 8.24.0 is the Linux image `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1) and
curl's own Windows build (LibreSSL); Curl was measured on Linux.

| Certificate message | curl, Linux | curl, Windows | Curl |
| --- | --- | --- | --- |
| 48,844 bytes | 0 | 0 | 0 |
| 65,124 bytes to 102,400 | 56, `Failure when receiving data from the peer` | the same | 0 |
| 102,401 bytes to about 105,000 | 60 | 56 | 0 before BL-7327, not measured since |
| more, to 256 KB | 60 | 56 | 7, naming `CryptoBufferExceeded` |
| more than 256 KB | 60 | 60 | 7, the same |

ngtcp2 holds about 64 KB of handshake bytes; the TLS library's own limits are 102,400 bytes in OpenSSL and 256 KB in LibreSSL (ADR-1898). Where between 48,844 and 65,124 bytes curl stops was not measured.

## Acceptance criteria

- [ ] The longest chain curl 8.24.0 accepts over HTTP/3 is measured on Windows and Linux, and Curl accepts no longer one and ends with the same exit code and message.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 822b3863 47f88e4b c271975f.
