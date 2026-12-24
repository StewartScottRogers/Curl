---
id: BL-7346
title: Word a malformed TLS handshake message as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/TlsHandshakeFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7346 — Word a malformed TLS handshake message as curl does

## Goal

A TLS handshake message that is malformed inside, but within its length limit, ends with curl 8.24.0's error text on the OpenSSL build.

## Context

Measured by session lane 3 on 2026-12-24 during BL-7327 on Linux with curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1), against a server on the same computer that sends a message of zero bytes at its longest accepted length.
The exit codes match; the words do not. Handshake failures are `TLS connect error: ...` with exit 35, the last two rows `OpenSSL SSL_read: ...` with exit 56.

| Message | curl 8.24.0 | Curl |
| --- | --- | --- |
| ServerHello | `error:0A00010F:SSL routines::bad length` | `error:0A00009F:SSL routines::length mismatch` |
| CertificateStatus, TLS 1.2 | `error:0A000149:SSL routines::unsupported status type` | `error:0A000417:SSL routines::ssl/tls alert illegal parameter` |
| ServerKeyExchange, TLS 1.2 | `error:0A00017A:SSL routines::wrong curve` | `error:0A000417:SSL routines::ssl/tls alert illegal parameter` |
| CertificateRequest, TLS 1.2 | `error:0A000168:SSL routines::signature algorithms error` | `error:0A00009F:SSL routines::length mismatch` |
| CertificateRequest, TLS 1.3 | `error:0A000070:SSL routines::missing sigalgs extension` | `error:0A00009F:SSL routines::length mismatch` |
| CertificateVerify, TLS 1.3 | `error:0A000172:SSL routines::wrong signature type` | `error:0A00009F:SSL routines::length mismatch` |
| Finished of another length, TLS 1.2 and TLS 1.3 | `error:0A00006F:SSL routines::bad digest length` | `error:0A00041B:SSL routines::tlsv1 alert decrypt error` |
| NewSessionTicket once connected, TLS 1.3 | `error:0A00009F:SSL routines::length mismatch, errno 0` | `Failure when receiving data from the peer` |
| CertificateRequest once connected, TLS 1.3 | `error:0A000070:SSL routines::missing sigalgs extension, errno 0` | `Failure when receiving data from the peer` |

Only a hostile or broken server sends these.

## Acceptance criteria

- [ ] Each row above ends with curl 8.24.0's text and exit code on the OpenSSL build.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected text (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
