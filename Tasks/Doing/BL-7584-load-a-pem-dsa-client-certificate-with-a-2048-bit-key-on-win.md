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
- [x] Measured curl 8.24.0 agrees on the same file.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- No product change: curl on Windows refuses this file too, and Curl already answers as it does (measured 2026-12-28, lane 5, a 2048-bit DSA certificate and PKCS#8 key, one PEM file and `--cert` with `--key`).
  - Schannel (Windows' curl 8.23.0; no 8.24.0 Schannel build at hand): exit 58, `schannel: Failed to import cert file <file>, last error is 0x80092002`. Curl over TCP prints the same, byte for byte.
  - LibreSSL (official curl 8.24.0): exit 58, `unknown certificate type` over TCP; with `--http3-only` exit 58 `Problem with the local SSL certificate`, and Curl the same. Already pinned by `LibreSslClientCertificateKeyTypeTests` (ADR-1914).
- The `CreateFromPem` failure (0x80090015) is only in `ClientCertificateLoader.LoadAsOpenSslBuild` with the OpenSSL library on Windows, which no Windows run reaches: every provider there matches the Schannel build. On Linux and macOS that path loads the key.
- So criterion 1 is left unticked: it asks Windows to load what curl there refuses.
- Not measured: a PEM `CURLOPT_SSLCERT_BLOB` in the Schannel build (the command line cannot pass one); Curl answers exit 58 `unable to set private key file`.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d1602de9 76137f44 aa16e487.
