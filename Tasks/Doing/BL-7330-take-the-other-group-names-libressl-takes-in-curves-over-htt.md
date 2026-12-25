---
id: BL-7330
title: Take the other group names LibreSSL takes in --curves over HTTP/3 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/LibreSslGroupList.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7330 — Take the other group names LibreSSL takes in --curves over HTTP/3 on Windows

## Goal

Over HTTP/3 on Windows, Curl takes every `--curves` name curl 8.24.0 takes, and exits as curl does for the names LibreSSL knows but cannot use.

## Context

Found in BL-7322 (ADR-1923, "Consequences"). Measured on 2026-12-24, curl 8.24.0's official Windows build (LibreSSL 4.4.1), `--http3-only`:

- Taken, each with a key share: `secp256k1` (0016), `P-224` and `secp224r1` (0015), `brainpoolP256r1`, `brainpoolP384r1` and `brainpoolP512r1` (001a to 001c).
- Exit 55, not 59: `B-571`, `sect571r1`, `K-283`, `sect163k1`, `secp160r1`, `secp192k1`, `prime192v1`, `P-192`. Its message was not kept: measure it again.

Curl refuses all of them with exit 59. `Curl.Tls` has no key share for these curves yet. TLS 1.3 servers do not choose these groups by default.

## Acceptance criteria

- [ ] Unit tests pin the groups, key shares, exit code and message for each name above as measured of curl.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 867ef5f6 c271975f.
