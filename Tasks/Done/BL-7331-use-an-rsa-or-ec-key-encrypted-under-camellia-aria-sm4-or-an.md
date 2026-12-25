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
completed: 2026-12-25
---
# BL-7331 — Use an RSA or EC --key encrypted under Camellia, ARIA, SM4 or an AES mode other than CBC

## Goal

The Linux build uses an RSA or EC `--key` in an `ENCRYPTED PRIVATE KEY` block whichever cipher of OpenSSL's default provider it is under, as curl does.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7315 (ADR-1915), with keys `openssl pkcs8 -topk8 -v2 <cipher>` wrote. curl 8.24.0 (OpenSSL 4.1.1) uses an RSA and an EC P-256 key under AES-256 in CBC, CFB and ECB mode, Camellia-256-CBC, ARIA-256-CBC and SM4-CBC. Curl uses the AES-256-CBC ones alone and refuses the rest with exit 43, `unable to set private key file: '<file>' type PEM`. By reading the code, it gives such a key to the base class library, which lacks those ciphers; `EncryptedPrivateKeyInfoDecryption` already decrypts the keys `HandBuiltPrivateKeyReader` reads, and has the ciphers once BL-7315 is in.

## Acceptance criteria

- [x] Unit tests load an RSA and an EC key under each of those ciphers, and refuse a wrong passphrase as curl is measured to.
- [x] The built Curl uses each key curl uses on Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 4 in commit 02d9489c44; decision in ADR-1934.

- **Cause.** An RSA or EC key in an `ENCRYPTED PRIVATE KEY` block went to `X509Certificate2.CreateFromEncryptedPem`, which has neither those ciphers nor OpenSSL's refusal of the legacy ones. `EncryptedPrivateKeyInfoDecryption.DecryptAs` now decrypts every such key under the ciphers of the library matched.
- **Measured** with 68 key files OpenSSL 3.5.9 wrote (RSA and EC, 34 encryptions each), with the right, a wrong and no passphrase, against `openssl s_server`: the built Curl on Linux gives curl 8.24.0's exit code and message for all 204. Before, it refused every AES mode but CBC, Camellia, ARIA and SM4, and used DES, RC2 and the PBES1 schemes with them, which curl refuses with exit 43.
- **Over HTTP/3 on Windows** (the reference curl over TCP against Curl over `--http3-only` without a QUIC server, so exit 43 or not is what is compared): the same but for DES in CFB mode, which curl uses and Curl refuses, filed as BL-7386. A wrong passphrase is exit 43 for every key.
- **Seen to fail without the fix:** 20 of the 40 cases of `EncryptedRsaAndEcClientKeyTests`, on Linux in a container with the old library. The others passed there: wrong passphrases, AES-CBC, ARIA with LibreSSL and a block that is no key.
## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 43224abe 1968cfaf c271975f.
- 2026-12-25: Doing -> Done. CI run 51762016590 passed
