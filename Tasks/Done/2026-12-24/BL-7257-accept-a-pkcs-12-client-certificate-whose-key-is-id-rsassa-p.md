---
id: BL-7257
title: Accept a PKCS#12 client certificate whose key is id-RSASSA-PSS
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7257 — Accept a PKCS#12 client certificate whose key is id-RSASSA-PSS

## Goal

On the OpenSSL build a `--cert-type P12` file whose key is `id-RSASSA-PSS` is used, as curl uses it.

## Context

Measured: curl 8.24.0 on Linux (OpenSSL), measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), with TLS 1.2 and 1.3. It gives exit 0 and signs with `rsa_pss_pss_sha256`. Curl on Linux, measured the same day, gives exit 58, `could not parse PKCS12 file`: `ClientCertificateLoader` gives a PKCS#12 file to the BCL loader, which cannot take such a key.

## Acceptance criteria

- [x] A focused unit test loads a PKCS#12 file with an `id-RSASSA-PSS` key as the OpenSSL build and signs with `rsa_pss_pss_sha256`.
- [x] A PKCS#12 file with an `rsaEncryption` or EC key loads as before.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: the BCL's PKCS#12 loader refuses the file. The BCL now gives the certificates and checks the MAC, and `Pkcs12FirstPrivateKey` finds the
  key, also an Ed25519, Ed448 or ML-DSA one (STD-598 of BL-7202). Fixed in the commit `fix(tls): BL-7257 ...`; ADR-1891.
- Tests: `Pkcs12HandBuiltKeyTests` (files OpenSSL 3.5.5 wrote, and generated ones), `Pkcs12KeyDerivationTests` (published vectors),
  `EncryptedPrivateKeyInfoDecryptionTests`. RSA and EC files stay pinned by `ClientCertificateLoaderTests` and `ClientCertificateChainTests`.
- Measured on 2026-12-24 on Linux: 27 PKCS#12 files, TLS 1.2 and 1.3, curl 8.24.0 beside Curl published without native AOT. The lines that agree
  went from 12 to 38 of 54. The 8 files left differ with an RSA key too, so they are tasks of their own: no key, no certificate, RC2, PBMAC1.
- Gates, from each library's own tests: Curl.Cryptography has no member outside them. Curl.Networking has the 8 that BL-7258's notes name, in
  files this task does not change, so the third box is left for CI's quality job.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 18427bb6 411c1320 c271975f.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
