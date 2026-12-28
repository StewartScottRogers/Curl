---
id: BL-7310
title: Honour the legacy renegotiation option of openssl.cnf in the OpenSSL build
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSystemPolicy.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7310 — Honour the legacy renegotiation option of openssl.cnf in the OpenSSL build

## Goal

Off Windows, `Options = UnsafeLegacyServerConnect` in the system's `openssl.cnf` lets a transfer go on with a TLS 1.2 server without secure renegotiation, as it does in curl.

## Context

Only read, not measured, in the review of BL-7274 on 2026-12-24. A TLS 1.2 server that sends no `renegotiation_info` is refused by default by curl's OpenSSL
build and by Curl alike. Administrators who must reach such a server set this option in the `system_default` section, and OpenSSL then goes on.
`OpenSslSystemPolicy` (BL-7301, ADR-1879) reads `CipherString`, `Ciphersuites`, `Groups` or `Curves`, and `SignatureAlgorithms`, but no `Options`, so Curl still
refuses. That is the safe answer, so this is no security fault. Start by measuring curl 8.24.0 with a server that leaves the extension out.

## Acceptance criteria

- [x] curl 8.24.0 is measured with and without the option against a TLS 1.2 server that sends no `renegotiation_info`, and Curl gives the same exit codes.
- [x] The option is part of the TLS session key (`TlsSessionVerificationKey`).
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `feat(tls): BL-7378, BL-7310, BL-7460`, amendment to ADR-1879. Measured against `gnutls-serv` with `%DISABLE_SAFE_RENEGOTIATION` and `-k`: without the option curl 8.24.0 and the built Curl exit 35, with `Options = UnsafeLegacyServerConnect` 0. A renegotiation without the extension is still refused; that was not measured.

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 7a9fcd9c 3a83b823 47f88e4b c271975f.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
