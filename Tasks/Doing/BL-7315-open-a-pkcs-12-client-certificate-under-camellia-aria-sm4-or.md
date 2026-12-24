---
id: BL-7315
title: Open a PKCS#12 client certificate under Camellia, ARIA, SM4 or an AES mode other than CBC
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/EncryptedPrivateKeyInfoDecryption.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7315 — Open a PKCS#12 client certificate under Camellia, ARIA, SM4 or an AES mode other than CBC

## Goal

On the OpenSSL build a `--cert-type P12` file under any cipher of OpenSSL's default provider is used, as curl uses it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7305 (ADR-1893) with curl 8.24.0 on Linux (OpenSSL 3.5.10 and 4.1.1, same output) and the built Curl. The files were made with `openssl pkcs12 -export -keypbe <cipher> -certpbe <cipher>` and hold an RSA key.

| Cipher (PBES2) | curl | Curl |
| --- | --- | --- |
| CAMELLIA-128-CBC, CAMELLIA-192-CBC, CAMELLIA-256-CBC, ARIA-128-CBC, ARIA-256-CBC, SM4-CBC, AES-256-CFB, AES-256-OFB, AES-256-ECB | exit 0 | exit 58, `could not parse PKCS12 file, check password, ... mac verify failure` |
| AES in CBC mode, 3DES, 2DES | exit 0 | exit 0 |

RSASSA-PSS and EC keys under Camellia give the same. The base class library reads only the second row, so both the key and the certificates of the first must be decrypted by hand. `Curl.Cryptography` has Camellia and ARIA; it has no SM4.

The LibreSSL curl on Windows refuses ARIA with exit 58, `unsupported cipher`, so its HTTP/3 dial must go on refusing it.

## Acceptance criteria

- [ ] Unit tests load a file under each cipher of the first row as the OpenSSL build, for an RSA key and an RSASSA-PSS key, with curl's result re-measured first.
- [ ] A wrong passphrase still ends with exit 58 and the `mac verify failure` text.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c5506dfc 98d25ec5 c271975f.
