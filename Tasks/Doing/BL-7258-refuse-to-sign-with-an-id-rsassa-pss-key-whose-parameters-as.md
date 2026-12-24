---
id: BL-7258
title: Refuse to sign with an id-RSASSA-PSS key whose parameters ask for a longer salt than the hash
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltPrivateKeyReader.cs, Security/Tls/Curl.Tls.UnitLibrary/RsaTlsSigningKey.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7258 — Refuse to sign with an id-RSASSA-PSS key whose parameters ask for a longer salt than the hash

## Goal

On the OpenSSL build a client key whose RSASSA-PSS parameters set a minimum salt length above the hash length fails the handshake as curl does.

## Context

Measured: curl 8.24.0 on Linux (OpenSSL), measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), with TLS 1.2 and 1.3. It gives exit 35, `TLS connect error: error:1C8000AC:Provider routines::pss saltlen too small`. Curl on Linux, measured the same day, signs and the server refuses it: exit 35 (TLS 1.2) and 56 (TLS 1.3), `tlsv1 alert internal error`. `HandBuiltPrivateKeyReader` takes the hash of the parameters and not the salt length.

## Acceptance criteria

- [ ] A focused unit test pins exit 35 and that text for a key whose parameters ask for a salt longer than its hash.
- [ ] A key whose minimum salt is at most the hash length still signs.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5804787b a4a92922 c271975f.
