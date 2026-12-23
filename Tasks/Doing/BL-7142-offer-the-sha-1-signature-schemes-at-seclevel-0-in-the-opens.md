---
id: BL-7142
title: Offer the SHA-1 signature schemes at @SECLEVEL=0 in the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7142 — Offer the SHA-1 signature schemes at @SECLEVEL=0 in the OpenSSL build

## Goal

At `--ciphers DEFAULT@SECLEVEL=0` the OpenSSL build's ClientHello offers the SHA-1 signature schemes, as curl 8.24.0's does.

## Context

Found in BL-7075 (ADR-1783), measured on 2026-12-23 on Linux against curl 8.24.0 on OpenSSL 4.1.1, with an RSA server certificate.

- curl's hello at level 0 also lists ecdsa_sha1 (0x0203), rsa_pkcs1_sha1 (0x0201) and dsa_sha1 (0x0202). Curl's does not.
- `--sigalgs RSA+SHA1 --tls-max 1.2 --ciphers DEFAULT@SECLEVEL=0`: curl exits 0, Curl exits 35 with `no ciphers available`.
- The same without `--tls-max`: both exit 35, curl with `tls alert handshake failure`, Curl with `no suitable signature algorithm`.

## Acceptance criteria

- [ ] The hello at `@SECLEVEL=0` lists the SHA-1 schemes curl 8.24.0 lists, and no other level does, pinned by unit tests.
- [ ] A TLS 1.2 server that signs with SHA-1 is accepted at level 0 and refused above it, as measured with curl 8.24.0.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 1557c2c7 43c91196 c271975f.
