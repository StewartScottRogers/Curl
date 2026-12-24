---
id: BL-7306
title: Accept a PKCS#12 client certificate protected by PBMAC1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7306 — Accept a PKCS#12 client certificate protected by PBMAC1

## Goal

On the OpenSSL build a `--cert-type P12` file whose MAC is PBMAC1 (RFC 9579) is used, as curl uses it.

## Context

Measured by session lane 4 on 2026-12-24 with curl 8.24.0 on Linux (`curlimages/curl:8.24.0`, OpenSSL 3.5.10) against `openssl s_server -Verify 3`, TLS 1.2 and 1.3, beside BL-7257 (ADR-1891): exit 0 for a file `openssl pkcs12 -export -pbmac1_pbkdf2` wrote, with an RSA key and with an RSASSA-PSS key. Curl gives exit 58, because the BCL's PKCS#12 loader does not check that MAC. The MAC has to be checked by hand before the contents are used, and a wrong passphrase stays exit 58.

## Acceptance criteria

- [ ] Unit tests load a PBMAC1 file with an RSA key and with an RSASSA-PSS key as the OpenSSL build.
- [ ] A wrong passphrase and a changed file are refused with curl's exit code and text, measured first.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c1c63f20 d4612b2e c271975f.
