---
id: BL-7584
title: Load a PEM DSA client certificate with a 2048-bit key on Windows
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7584 — Load a PEM DSA client certificate with a 2048-bit key on Windows

## Goal

A `--cert-type PEM` DSA client certificate with a 2048-bit key loads and signs on Windows, as it does with curl's OpenSSL build.

## Context

Found while fixing BL-7573: `ClientCertificateLoader.LoadAsOpenSslBuild` with a PEM file holding a certificate and its 2048-bit DSA key fails every time with `unable to set private key file`, because `X509Certificate2.CreateFromPem` throws `0x80090015 Provider's public key is invalid` on Windows. A 1024-bit key loads, and the same 2048-bit key loads from PKCS#12. Start at `CombineWithKey` and `Reimport`; `Pkcs12DsaPrivateValue` explains how Windows' import reads DSA values.

## Acceptance criteria

- [ ] A test loads a 2048-bit DSA PEM client certificate on Windows and verifies what its key signs.
- [ ] Measured curl 8.24.0 agrees on the same file.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d1602de9 76137f44 aa16e487.
