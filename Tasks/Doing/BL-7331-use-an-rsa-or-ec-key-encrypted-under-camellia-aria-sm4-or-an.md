---
id: BL-7331
title: Use an RSA or EC --key encrypted under Camellia, ARIA, SM4 or an AES mode other than CBC
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7331 — Use an RSA or EC --key encrypted under Camellia, ARIA, SM4 or an AES mode other than CBC

## Goal

The Linux build uses an RSA or EC `--key` in an `ENCRYPTED PRIVATE KEY` block whichever cipher of OpenSSL's default provider it is under, as curl does.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7315 (ADR-1915), with keys `openssl pkcs8 -topk8 -v2 <cipher>` wrote. curl 8.24.0 (OpenSSL 4.1.1) uses an RSA and an EC P-256 key under AES-256 in CBC, CFB and ECB mode, Camellia-256-CBC, ARIA-256-CBC and SM4-CBC. Curl uses the AES-256-CBC ones alone and refuses the rest with exit 43, `unable to set private key file: '<file>' type PEM`. By reading the code, it gives such a key to the base class library, which lacks those ciphers; `EncryptedPrivateKeyInfoDecryption` already decrypts the keys `HandBuiltPrivateKeyReader` reads, and has the ciphers once BL-7315 is in.

## Acceptance criteria

- [ ] Unit tests load an RSA and an EC key under each of those ciphers, and refuse a wrong passphrase as curl is measured to.
- [ ] The built Curl uses each key curl uses on Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 43224abe 1968cfaf c271975f.
