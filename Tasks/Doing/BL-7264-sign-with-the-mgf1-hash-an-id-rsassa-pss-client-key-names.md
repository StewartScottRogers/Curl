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
completed:
---
# BL-7264 — Sign with the MGF1 hash an id-RSASSA-PSS client key names

## Goal

On the OpenSSL build a client key whose RSASSA-PSS parameters name SHA-1 for MGF1 beside a SHA-256 hash signs so that the server accepts it, as curl does.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), against `openssl s_server` with TLS 1.2 and 1.3. curl 8.24.0 gives exit 0, the server naming `rsa_pss_pss_sha256`. Curl on Linux gives exit 35 (TLS 1.2) and 56 (TLS 1.3), `tlsv1 alert decrypt error`: the BCL's PSS always uses the signature's hash for MGF1. Such a key needs a PSS signature made by hand (`Curl.Cryptography`).

## Acceptance criteria

- [ ] A focused unit test signs with such a key and verifies the signature with MGF1 over SHA-1.
- [ ] Curl on Linux gives exit 0 against `openssl s_server -Verify 3` for TLS 1.2 and 1.3.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c83d96a6 ebd04901 c271975f.
