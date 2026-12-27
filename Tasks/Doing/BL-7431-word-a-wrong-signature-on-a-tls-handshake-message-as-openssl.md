---
id: BL-7431
title: Word a wrong signature on a TLS handshake message as OpenSSL does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSignatureFailure.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7431 — Word a wrong signature on a TLS handshake message as OpenSSL does

## Goal

A TLS handshake message whose signature is wrong ends with the text of curl's OpenSSL build.

## Context

Found by session lane 6 on 2026-12-27 during BL-7415, on Linux with `curlimages/curl:8.24.0` (OpenSSL 3.5.10) and a server on the same computer.

The server sends a TLS 1.3 CertificateVerify whose signature does not match the messages before it. Both exit 35 and send the `decrypt error` alert, with and without `-v`:

| | Text |
| --- | --- |
| curl 8.24.0 | `curl: (35) TLS connect error: error:030000EA:digital envelope routines::provider signature failure` |
| Curl | `curl: (35) TLS connect error: error:0A00041B:SSL routines::tlsv1 alert decrypt error` |

Only this one case was measured. Measure the other kinds of key, and the signature of a TLS 1.2 ServerKeyExchange, before pinning a text. ADR-1817 has the texts for a wrongly signed certificate, which differ by the kind of key (`OpenSslSignatureFailure`).

## Acceptance criteria

- [ ] A wrong CertificateVerify signature and a wrong ServerKeyExchange signature end with curl 8.24.0's text for each kind of key, or an ADR says why not.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each text and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a9fc223b b423458d c271975f.
