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
completed: 2026-12-28
---
# BL-7584 — Load a PEM DSA client certificate with a 2048-bit key on Windows

## Goal

A `--cert-type PEM` DSA client certificate with a 2048-bit key loads and signs on Windows, as it does with curl's OpenSSL build.

## Context

Found while fixing BL-7573: with the OpenSSL library on Windows, `ClientCertificateLoader.LoadAsOpenSslBuild` fails a PEM file holding a certificate and its 2048-bit DSA key with `unable to set private key file` (`X509Certificate2.CreateFromPem` throws `0x80090015`). No Windows run takes that path: every provider there loads as the Schannel build (or LibreSSL over HTTP/3), and curl on Windows refuses the file too.

## Acceptance criteria

- [x] Curl on Windows ends as curl 8.24.0 (Schannel) does for a 2048-bit DSA PEM certificate: exit 58 with the same text
- [x] Measured curl 8.24.0 agrees on the same file.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- No product change: curl on Windows refuses this file too, and Curl already answers as it does (measured 2026-12-28, lane 5, a 2048-bit DSA certificate and PKCS#8 key, one PEM file and `--cert` with `--key`).
  - Schannel (curl 8.24.0, the PortableGit ucrt64 reference; Windows' 8.23.0 the same): exit 58, `schannel: Failed to import cert file <file>, last error is 0x80092002`, as one file and with `--key`. Curl over TCP prints the same, byte for byte.
  - LibreSSL (official curl 8.24.0): exit 58, `unknown certificate type` over TCP; with `--http3-only` exit 58 `Problem with the local SSL certificate`, and Curl the same. Already pinned by `LibreSslClientCertificateKeyTypeTests` (ADR-1914).
- The `CreateFromPem` failure (0x80090015) is only in `ClientCertificateLoader.LoadAsOpenSslBuild` with the OpenSSL library on Windows, which no Windows run reaches: every provider there matches the Schannel build. On Linux and macOS that path loads the key.
- Criterion 1 was reworded by the coordinator's direction to what curl does; it first asked for the key to load and sign.
- A PEM `CURLOPT_SSLCERT_BLOB` in the Schannel build, read in curl 8.24.0 `lib/vtls/schannel.c` (not run): curl refuses every PEM blob with exit 58, Curl loads one. Reported to the coordinator.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d1602de9 76137f44 aa16e487.
- 2026-12-28: Doing -> Backlog. Criterion 1 reworded after the measurement; claimed again with it
- 2026-12-28: Backlog -> Doing. Criteria at claim: 086ee822 76137f44 aa16e487.
- 2026-12-28: Doing -> Done. Measured on 2026-12-28: curl 8.24.0 (Schannel) refuses the same file with exit 58 and the same text, so Curl needs no change
