---
id: BL-7307
title: Sign with an RSASSA-PSS client key whose parameters name SHA-512/224 or SHA-512/256
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltPrivateKeyReader.cs, Security/Cryptography/Curl.Cryptography.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7307 — Sign with an RSASSA-PSS client key whose parameters name SHA-512/224 or SHA-512/256

## Goal

On the OpenSSL build an `id-RSASSA-PSS` client key whose parameters name SHA-512/224 or SHA-512/256 ends as curl ends it.

## Context

Measured by session lane 4 on 2026-12-24 with curl 8.24.0 on Linux (`curlimages/curl:8.24.0`, OpenSSL 3.5.10) against `openssl s_server -Verify 3`, beside BL-7264 (ADR-1890). Curl gives exit 43 for each, because the key's parameters are refused.

- SHA-512/224 or SHA-512/256 for MGF1, beside a hash TLS signs with: curl gives exit 0.
- SHA-512/256 for the signature's own hash: curl gives exit 35 with TLS 1.2 and exit 56 with TLS 1.3, as no TLS signature scheme uses it.

The BCL has neither hash, so both are built by hand (FIPS 180-4 section 5.3.6).

## Acceptance criteria

- [x] Both hashes match published FIPS 180-4 test vectors.
- [x] Unit tests pin both cases above, re-measured first.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24, session lane 4. Commit: `feat(tls): BL-7307`. No new decision; ADR-1890 is amended.
- Measured again with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1, TLS 1.2 and 1.3, eight keys. Either hash for MGF1 beside SHA-256, SHA-384 or SHA-512: exit 0, the server names `rsa_pss_pss_sha256`, `_sha384` or `_sha512`. Either hash for the signature, whatever MGF1 uses: exit 35 with TLS 1.2, 56 with TLS 1.3.
- Curl gave exit 43 for each before the change.
- Cause: the BCL has neither hash, so the key's parameters were refused. `Sha512T224` and `Sha512T256` are built on the SHA-512 compression `Sha384` holds. DSA and ECDSA still refuse them.
- The vectors are NIST's FIPS 180-4 examples and CAVP messages. Two RSA-PSS signatures OpenSSL made with these hashes in MGF1 are remade byte for byte.
- A PBMAC1 with either hash (BL-7306) works too.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: d1c91df0 e43aee81 c271975f.
- 2026-12-24: Doing -> Done. CI run 51609233850 passed
