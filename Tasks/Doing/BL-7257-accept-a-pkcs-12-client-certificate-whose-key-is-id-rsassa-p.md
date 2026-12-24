---
id: BL-7257
title: Accept a PKCS#12 client certificate whose key is id-RSASSA-PSS
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7257 — Accept a PKCS#12 client certificate whose key is id-RSASSA-PSS

## Goal

On the OpenSSL build a `--cert-type P12` file whose key is `id-RSASSA-PSS` is used, as curl uses it.

## Context

Measured: curl 8.24.0 on Linux (OpenSSL), measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), with TLS 1.2 and 1.3. It gives exit 0 and signs with `rsa_pss_pss_sha256`. Curl on Linux, measured the same day, gives exit 58, `could not parse PKCS12 file`: `ClientCertificateLoader` gives a PKCS#12 file to the BCL loader, which cannot take such a key.

## Acceptance criteria

- [ ] A focused unit test loads a PKCS#12 file with an `id-RSASSA-PSS` key as the OpenSSL build and signs with `rsa_pss_pss_sha256`.
- [ ] A PKCS#12 file with an `rsaEncryption` or EC key loads as before.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 18427bb6 411c1320 c271975f.
