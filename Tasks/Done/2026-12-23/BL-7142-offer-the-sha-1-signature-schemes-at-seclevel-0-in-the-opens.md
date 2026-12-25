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
completed: 2026-12-23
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

- [x] The hello at `@SECLEVEL=0` lists the SHA-1 schemes curl 8.24.0 lists, and no other level does, pinned by unit tests.
- [x] A TLS 1.2 server that signs with SHA-1 is accepted at level 0 and refused above it, as measured with curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit 8bae256d3b. Decision and measurements: ADR-1797. Cause: `OpenSslSignatureAlgorithmList` dropped the SHA-1 schemes at every level.
- Compared on Linux with curl 8.24.0 on OpenSSL 4.1.1, 55 transfers against `openssl s_server` (RSA and ECDSA servers, signing with SHA-1 or not, levels 0, 1
  and default): every exit code is the same. A SHA-1 server is accepted at level 0 alone. The TLS 1.3 handshake has no SHA-1 rule, so refuses such a signature.
- Text still differs in three ways: `ssl/tls alert` where OpenSSL 4 says `tls alert`, DSA-only lists (BL-7230), and the schemes OpenSSL 4 adds (BL-7231).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 1557c2c7 43c91196 c271975f.
- 2026-12-23: Doing -> Done. CI run 51411693992 passed
