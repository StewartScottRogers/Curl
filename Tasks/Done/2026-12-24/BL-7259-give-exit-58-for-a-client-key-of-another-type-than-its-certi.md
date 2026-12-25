---
id: BL-7259
title: Give exit 58 for a client key of another type than its certificate on the OpenSSL build
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7259 — Give exit 58 for a client key of another type than its certificate on the OpenSSL build

## Goal

On the OpenSSL build a client key of another type than its certificate gives exit 58, as curl does.

## Context

Measured: curl 8.24.0 on Linux (OpenSSL), measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), with TLS 1.2 and 1.3. An `id-RSASSA-PSS` key with an `rsaEncryption` certificate gives exit 58, `Private key does not match the certificate public key`; another PSS key than the certificate's gives exit 43, `unable to set private key file`. Curl on Linux, measured the same day, gives 43 for both. Other pairs of types (EC with RSA) were not measured.

## Acceptance criteria

- [x] curl 8.24.0 is measured for the pairs of key and certificate types, and the table is in this task.
- [x] Unit tests pin the exit code and text of each measured pair.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured on 2026-12-24 with curl 8.24.0 on OpenSSL 3.5.10; TLS 1.2 and 1.3 give the same. "58" is exit 58, `Private key does not match the
certificate public key`. "43" is exit 43, `unable to set private key file: '<name>' type PEM`, for another key of that type (EC: P-256 with
P-384 and with another P-256 key; PSS: another key, and one restricted to SHA-512).

| Certificate | RSA key | PSS | EC | Ed25519 | Ed448 | ML-DSA-44 | ML-DSA-65 | DSA |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| RSA | 43 | 58 | 58 | 58 | 58 | 58 | 58 | 58 |
| RSASSA-PSS | 58 | 43 | 58 | 58 | 58 | 58 | 58 | 58 |
| EC | 58 | 58 | 43 | 58 | 58 | 58 | 58 | 58 |
| Ed25519 | 58 | 58 | 58 | 43 | 58 | 58 | 58 | 58 |
| Ed448 | 58 | 58 | 58 | 58 | - | 58 | 58 | 58 |
| ML-DSA-44 | 58 | 58 | 58 | 58 | 58 | - | 58 | 58 |
| ML-DSA-65 | 58 | 58 | 58 | 58 | 58 | 58 | - | 58 |
| DSA | 58 | 58 | 58 | 58 | 58 | 58 | 58 | - |

"-" was not measured; Curl gives 43 there, as for the other types. An RSA certificate with an X25519 key is 43.

The official Windows build of curl 8.24.0 (LibreSSL), `--http3-only`: RSA and PSS are one type and EC the other. RSA or PSS with EC, and EC with
RSA or PSS, are 58; RSA with PSS, and any other key type, are 43. It refuses every other certificate itself (exit 58, `unknown certificate type`).

- Cause: `ClientCertificateLoader` gave exit 43 for every key that is not the certificate's. `ClientPrivateKeyAlgorithm` now reads the key's type
  first. Fixed in the commit `fix(tls): BL-7259 ...`; ADR-1892.
- Curl beside curl afterwards: Linux, 95 mismatched and 4 matching pairs with TLS 1.2 and 1.3, 198 of 198 lines the same; Windows with
  `--http3-only`, 27 of 27 pairs the same exit code and text.
- `HandBuiltPrivateKeyReaderTests` pinned exit 43 for an Ed25519 certificate with an Ed448 key, which curl contradicts; that row is now X25519.
- Gates, from the library's own tests: no member this task changes is outside them. The third box is left for CI's quality job because of the 8
  members of Curl.Networking that BL-7258's notes name.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 6166466d b0b0229c c271975f.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
