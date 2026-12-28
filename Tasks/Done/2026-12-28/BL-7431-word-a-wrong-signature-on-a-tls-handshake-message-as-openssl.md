---
id: BL-7431
title: Word a wrong signature on a TLS handshake message as OpenSSL does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/TlsRefusedSignature.cs, Security/Tls/Curl.Tls.UnitLibrary/TlsHandshakeFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSignatureFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12EcKeyCurve.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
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

- [x] A wrong CertificateVerify signature and a wrong ServerKeyExchange signature end with curl 8.24.0's text for each kind of key, or an ADR says why not.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each text and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed in 5e68f45064 (ADR-1994). Cause: the handshake's failure did not carry the refused signature, so that the text came from the alert alone.

Measured on 2026-12-27 on Linux with curl 8.24.0: 211 wrong signatures with RSA, RSA-PSS, ECDSA, DSA, Ed25519, Ed448 and ML-DSA keys over TLS 1.3, 1.2 and 1.0. Curl gives curl's texts, except where a random signature differs between two runs. ML-DSA is pinned by a unit test only: the OpenSSL 3.0.13 that Curl ran on cannot read such a certificate.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a9fc223b b423458d c271975f.
- 2026-12-27: Doing -> Done. CI run 52102725360 passed
