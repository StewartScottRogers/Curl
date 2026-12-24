---
id: BL-7284
title: Accept a good stapled OCSP response with bytes after it for --cert-status
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspBasicResponse.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7284 — Accept a good stapled OCSP response with bytes after it for --cert-status

## Goal

`--cert-status` accepts a good stapled OCSP response that has bytes after it, as curl 8.24.0 does.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7144 (ADR-1868) with curl 8.24.0 and `--http3-only`, on Windows and Linux: a good response with two more bytes after it is `SSL certificate status: good (0)`. `OcspBasicResponse.Read` refuses bytes after the response, so Curl ends with exit 91 `Invalid OCSP response` (compared on both). TCP and the revocation check of the Schannel build, which share the reader, were not measured.

## Acceptance criteria

- [x] A good response with bytes after it passes `--cert-status` over HTTP/3, pinned by a unit test, and over TCP on Linux as curl 8.24.0 is measured there.
- [x] The revocation check of the Schannel build answers as before unless curl is measured to differ.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24, session lane 4. Commit: `fix(tls): BL-7284`. Decision and full table: ADR-1894.
- Cause: `OcspBasicResponse` refused any byte after the `OCSPResponse`, and after the `BasicOCSPResponse` in its octet string. curl reads the first of each and stops.
- Measured with 24 stapled responses: curl 8.24.0 on Linux over TCP (OpenSSL 3.5.10 and 4.1.1) and HTTP/3 (4.1.1), on Windows over both (LibreSSL). A good response passes whatever follows it. A revoked, unknown, expired, forged or `tryLater` one, or one for another certificate, fails as it does alone, a good response after it or not.
- The Schannel build was measured to differ from Curl too, with the curl 8.23.0 Windows carries: its revocation check takes a good response with bytes after it, stapled or fetched, and still ends with exit 60 for a revoked one. So both checks changed.
- `OcspStapleTrailingBytesTests` and the HTTP/3 rows in `TcpConnectorQuicTests.CertificateStatus.cs` pin it; 22 of them failed before the fix. Curl.Tls.UnitTests 1490 passed, Curl.Networking.UnitTests 7021 passed, the OCSP tests of both also in a Linux container.
- Gates: no changed member fails.
- Follow-up: BL-7317, responses written in BER.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5b37f76c b7576e6a c271975f.
- 2026-12-24: Doing -> Done. CI run 51577866963 passed
