---
id: BL-7305
title: Answer as curl for a PKCS#12 client certificate without a key or certificate, or under RC2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12FirstPrivateKey.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7305 — Answer as curl for a PKCS#12 client certificate without a key or certificate, or under RC2

## Goal

On the OpenSSL build a `--cert-type P12` file that holds no key, holds no certificate, or is encrypted with RC2 ends as curl ends it.

## Context

Measured by session lane 4 on 2026-12-24 with curl 8.24.0 on Linux (`curlimages/curl:8.24.0`, OpenSSL 3.5.10) against `openssl s_server -Verify 3`, TLS 1.2 and 1.3, beside BL-7257 (ADR-1891). RSA and RSASSA-PSS files give the same in curl.

| File | curl | Curl |
| --- | --- | --- |
| A certificate and no key | exit 58, `could not load PKCS12 client certificate, ... passed a null parameter` | exit 35 with TLS 1.2, 56 with TLS 1.3 |
| A key and no certificate | exit 58, the same text | exit 58, `could not parse PKCS12 file, check password, ... mac verify failure` |
| Encrypted with RC2-40 | exit 58, `could not parse PKCS12 file, check password, OpenSSL error error:0308010C:digital envelope routines::unsupported` | exit 0 for an RSA key; exit 58 with the `mac verify failure` text for an RSASSA-PSS key |

## Acceptance criteria

- [ ] Unit tests pin the exit code and text of each row, re-measured first, for an RSA key and an RSASSA-PSS key.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 0a1cc676 c271975f.
