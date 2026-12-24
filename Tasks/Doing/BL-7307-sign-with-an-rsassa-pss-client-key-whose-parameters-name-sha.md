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
completed:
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

- [ ] Both hashes match published FIPS 180-4 test vectors.
- [ ] Unit tests pin both cases above, re-measured first.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: d1c91df0 e43aee81 c271975f.
