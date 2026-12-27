---
id: BL-7455
title: Expand --ciphers aliases over every OpenSSL TLS 1.2 suite on the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherSuites.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslCipherString.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7455 — Expand --ciphers aliases over every OpenSSL TLS 1.2 suite on the OpenSSL build

## Goal

On the OpenSSL build, `--ciphers` aliases such as `ALL`, `HIGH`, `DEFAULT` and `AESCCM` select the same TLS 1.2 suites, in the same order, as curl 8.24.0 on OpenSSL 3.5 does.

## Context

BL-7420 (ADR-0817 amendment) made every suite name work, but the added CCM, ARIA, Camellia, anonymous and NULL suites are selected by name only, so no alias and no `DEFAULT` list holds them. Found by reading the code and `openssl ciphers`; not yet measured against curl.

## Acceptance criteria

- [ ] For each alias `openssl ciphers` accepts, the suites Curl offers match those curl 8.24.0 offers, measured from the ClientHello.
- [ ] The default ClientHello with no `--ciphers` still matches curl's.
- [ ] Focused unit tests in `Curl.Networking.UnitTests` pin them, and the four quality gates hold.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: f891d43d 8348e09f cbbcb88d.
