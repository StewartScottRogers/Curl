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
completed:
---
# BL-7259 — Give exit 58 for a client key of another type than its certificate on the OpenSSL build

## Goal

On the OpenSSL build a client key of another type than its certificate gives exit 58, as curl does.

## Context

Measured: curl 8.24.0 on Linux (OpenSSL), measured by session lane 3 on 2026-12-23 beside BL-7170 (ADR-1865), with TLS 1.2 and 1.3. An `id-RSASSA-PSS` key with an `rsaEncryption` certificate gives exit 58, `Private key does not match the certificate public key`; another PSS key than the certificate's gives exit 43, `unable to set private key file`. Curl on Linux, measured the same day, gives 43 for both. Other pairs of types (EC with RSA) were not measured.

## Acceptance criteria

- [ ] curl 8.24.0 is measured for the pairs of key and certificate types, and the table is in this task.
- [ ] Unit tests pin the exit code and text of each measured pair.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 6166466d b0b0229c c271975f.
