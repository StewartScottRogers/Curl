---
id: BL-7352
title: Refuse a PKCS#12 file whose encrypted key is broken with exit 58 instead of a crash or exit 2
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7352 — Refuse a PKCS#12 file whose encrypted key is broken with exit 58 instead of a crash or exit 2

## Goal

A `--cert-type P12` file whose MAC is right and whose encrypted key is empty, cut short or altered ends with exit 58 on every platform, over TCP as over HTTP/3.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7316 (ADR-1932), over TCP, with files made for the purpose: a right MAC, a certificate, and a key bag under PBES2 with AES-256-CBC whose ciphertext was replaced.

| Ciphertext of the key | curl 8.24.0 (LibreSSL on Windows, OpenSSL on Linux) | Curl on Windows | Curl on Linux |
| --- | --- | --- | --- |
| Empty | exit 58, `wrong final block length` | exit 2, `inputCount ('0') must be a non-negative and non-zero value` | the same exit 2 |
| 17 bytes | exit 58, `wrong final block length` | exit 2, `TransformBlock may only process bytes in block sized increments` | the same exit 2 |
| 16 zero bytes | exit 58, `bad decrypt` | the process ends with 0xC0000005 | exit 58 |
| 16 random or 32 zero bytes | exit 58, `bad decrypt` (measured on Windows alone) | the process ends with 0xC0000005 | not measured |
| 1232 random bytes | exit 58, `bad decrypt` | exit 58 | exit 58 |

The crash is in Windows' own `PFXImportCertStore`, which `X509CertificateLoader` calls; the `curl.exe` in Windows, which uses Schannel, ends the same way. The exit 2 is probably an exception that is not a `CryptographicException`, the only kind `ClientCertificateLoader` catches there; that is read from the code, not traced. Over HTTP/3 on Windows all of these exit 58 since BL-7316, because `LoadPkcs12DecryptedByHand` decrypts the file first.

## Acceptance criteria

- [ ] Unit tests pin exit 58 for each row, for the Schannel and the OpenSSL reader.
- [ ] The built Curl exits 58 for each row on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ccd94aa3 b3ab1389 c271975f.
