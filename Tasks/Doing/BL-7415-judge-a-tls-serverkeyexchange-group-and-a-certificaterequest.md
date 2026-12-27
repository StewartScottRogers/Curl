---
id: BL-7415
title: Judge a TLS ServerKeyExchange group and a CertificateRequest context in OpenSSL's order
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12EcdheParameters.cs, Security/Tls/Curl.Tls.UnitLibrary/CertificateRequest.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7415 — Judge a TLS ServerKeyExchange group and a CertificateRequest context in OpenSSL's order

## Goal

Two TLS messages from a broken server end with curl 8.24.0's error text on the OpenSSL build.

## Context

Left over from BL-7346 (ADR-1967, "Consequences"). Measured by session lane 6 on 2026-12-26 with `curlimages/curl:8.24.0` (OpenSSL 3.5.10) and OpenSSL 4.1.1, which agree:

| Message | curl 8.24.0 | Curl |
| --- | --- | --- |
| TLS 1.2 ServerKeyExchange, cut short, of a group not offered | `error:0A00017A:SSL routines::wrong curve` | `error:0A00009F:SSL routines::length mismatch` |
| TLS 1.3 CertificateRequest with a context that is not empty, during the handshake | read on: the handshake continues | `error:0A000417:SSL routines::ssl/tls alert illegal parameter` |

Both exit 35 against the measuring server. The first is right in Curl when the message is whole.

## Acceptance criteria

- [ ] Both rows match curl 8.24.0 on the OpenSSL build, measured again first, or an ADR says why not.
- [ ] A focused unit test in `Curl.Tls.UnitTests` pins each (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: d2f39e33 a566c0c3 c271975f.
