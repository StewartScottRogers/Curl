---
id: BL-7513
title: Check the server's certificate chain under the OpenSSL build's Suite B mode as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.SecurityLevel.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7513 — Check the server's certificate chain under the OpenSSL build's Suite B mode as curl does

## Goal

Under Suite B the OpenSSL build accepts and refuses the server certificate chains curl 8.24.0 on OpenSSL 3.5.10 does.

## Context

BL-7460 (amendment to ADR-0817) matches the ClientHello only. In Suite B mode OpenSSL also checks the chain: P-256 or P-384 keys signed with the matching digest. Not measured yet.

## Acceptance criteria

- [x] curl 8.24.0 is measured with `--ciphers SUITEB128` against an RSA chain and a P-521 chain with and without `-k`, and Curl gives the same exit codes, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- curl 8.24.0 / OpenSSL 3.5.10, `--tls-max 1.2`: RSA issuer exit 60 (57), P-521 issuer 60 (58), bad digest 59, level not allowed 60, P-384 under P-256 61; an RSA or P-521 server key fails in the handshake (35).
- Under `-k` every refused chain exits 0 with `%{ssl_verify_result}` 20. At TLS 1.3 this server answers `illegal parameter` to curl and Curl alike.
- Built Curl on Linux gave the same exit codes and texts, except the key-exchange `wrong curve` refusal of a P-384 key under AES128: BL-7541.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: aed29f5b aa16e487.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
