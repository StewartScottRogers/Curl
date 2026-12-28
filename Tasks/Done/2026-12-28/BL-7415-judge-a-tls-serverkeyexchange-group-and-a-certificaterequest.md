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
completed: 2026-12-27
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

- [x] Both rows match curl 8.24.0 on the OpenSSL build, measured again first, or an ADR says why not.
- [x] A focused unit test in `Curl.Tls.UnitTests` pins each (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 6 on 2026-12-27 in `33fc241843`; ADR-1990.

- **Cause.** Curl read the whole ServerKeyExchange before it looked at the group, and refused any context in a CertificateRequest during the handshake.
- **Measured** with `curlimages/curl:8.24.0`: the first row matches with and without `-v`. For the second, eight cases with a context during or after the handshake, with and without a client certificate, all match: exit 0, and the server checked that the Certificate echoes the context.
- **By build.** Only the OpenSSL build accepts the context during the handshake (`Tls13ClientSettings.AcceptsCertificateRequestContextInHandshake`). curl 8.24.0's Schannel build refuses it with exit 35. QUIC still refuses it: not measured.
- **Tests.** `MalformedHandshakeMessageTests` and `CertificateRequestContextTests` in `Curl.Tls.UnitTests`; `CertificateRequestContextByBuildTests` in `Curl.Networking.UnitTests`.
- **Gates.** `Curl.Tls` is at 100% lines and branches with no failing member, three times alike. In `Curl.Networking` no member changed here fails. CI's quality job passed on `e714816ebc` (run 52081967008).
- **Follow-up.** BL-7431, the text for a wrong handshake signature.

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: d2f39e33 a566c0c3 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
