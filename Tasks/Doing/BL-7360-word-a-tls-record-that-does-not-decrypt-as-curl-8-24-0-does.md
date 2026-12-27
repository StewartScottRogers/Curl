---
id: BL-7360
title: Word a TLS record that does not decrypt as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7360 — Word a TLS record that does not decrypt as curl 8.24.0 does

## Goal

On the OpenSSL build, a TLS record that does not decrypt ends with curl 8.24.0's error text.

## Context

Measured by session lane 3 on 2026-12-24 during BL-7325 on Linux, with a server on the same computer that sends a record of zero bytes once connected. curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601`, built with OpenSSL 4.1.1. Both exit 56.

| | curl 8.24.0 | Curl |
| --- | --- | --- |
| TLS 1.2 | `OpenSSL SSL_read: OpenSSL/4.1.1: error:1C800066:Provider routines::cipher operation failed, errno 0` | `OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000119:SSL routines::decryption failed or bad record mac, errno 0` |
| TLS 1.3 | `...error:1C800064:Provider routines::bad decrypt, errno 0` | the same as over TLS 1.2 |

ADR-1664 pinned Curl's text from an OpenSSL 3.5.5 build. Only one cipher suite for each version was measured, and which ones was not recorded. Whether the text follows the version of OpenSSL or the cipher suite is not known.

## Acceptance criteria

- [ ] curl 8.24.0's text is measured for each kind of cipher suite Curl offers, over TLS 1.2 and TLS 1.3, once connected and during the handshake.
- [ ] Curl gives that text, or an ADR says why it keeps the one of ADR-1664.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected text (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: ee72e741 a14589f9 cbb2dc70 c271975f.
