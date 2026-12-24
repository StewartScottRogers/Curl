---
id: BL-7264
title: Sign with the MGF1 hash an id-RSASSA-PSS client key names
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/RsaTlsSigningKey.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltPrivateKeyReader.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7264 — Sign with the MGF1 hash an id-RSASSA-PSS client key names

## Goal

On the OpenSSL build a client key whose RSASSA-PSS parameters name SHA-1 for MGF1 beside a SHA-256 hash signs so that the server accepts it, as curl does.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), against `openssl s_server` with TLS 1.2 and 1.3. curl 8.24.0 gives exit 0, the server naming `rsa_pss_pss_sha256`. Curl on Linux gives exit 35 (TLS 1.2) and 56 (TLS 1.3), `tlsv1 alert decrypt error`: the BCL's PSS always uses the signature's hash for MGF1. Such a key needs a PSS signature made by hand (`Curl.Cryptography`).

## Acceptance criteria

- [x] A focused unit test signs with such a key and verifies the signature with MGF1 over SHA-1.
- [x] Curl on Linux gives exit 0 against `openssl s_server -Verify 3` for TLS 1.2 and 1.3.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: the BCL's RSA-PSS always uses the signature's hash for MGF1. `Curl.Cryptography` now has `RsaPssSigning`, which `RsaTlsSigningKey`
  uses when the key names another hash. Fixed in the commit `fix(tls): BL-7264 ...`; ADR-1890.
- Tests: `RsaPssSigningTests` (PKCS #1's published vectors, OpenSSL 3.5.5's signatures remade byte for byte, the BCL's verification),
  `RsaPssKeyRestrictionTests`, `RsaPssClientKeyTests`, `RsaPssSignatureParametersTests`.
- Measured on 2026-12-24 on Linux: 20 client keys (each hash with other MGF1 hashes, and BL-7258's salts), TLS 1.2 and 1.3. Curl's 40 results equal
  curl 8.24.0's, exit code, text and signature scheme alike, but for the OpenSSL version number each prints. Curl was published without native AOT.
- Gates, from each library's own tests: Curl.Cryptography and Curl.Tls have no member outside them. Curl.Networking has the 8 that BL-7258's notes
  name, in files this task does not change, so the third box is left for CI's quality job.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c83d96a6 ebd04901 c271975f.
- 2026-12-24: Doing -> Done. CI run 51556096224 passed
