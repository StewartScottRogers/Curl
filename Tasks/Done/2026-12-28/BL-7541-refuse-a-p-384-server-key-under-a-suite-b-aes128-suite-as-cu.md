---
id: BL-7541
title: Refuse a P-384 server key under a Suite B AES128 suite as curl's OpenSSL build does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary, Security/Tls/Curl.Tls.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7541 — Refuse a P-384 server key under a Suite B AES128 suite as curl's OpenSSL build does

## Goal

Under a Suite B AES128 suite, Curl refuses a P-384 server key as curl 8.24.0 on OpenSSL does.

## Context

Measured in BL-7513 (curl 8.24.0, OpenSSL 3.5.10, TLS 1.2): with `--ciphers SUITEB128` and a server that picks `ECDHE-ECDSA-AES128-GCM-SHA256`, a P-384 server key ends in exit 35
`TLS connect error: error:0A00017A:SSL routines::wrong curve`, with and without `-k`; a chain Suite B refuses is reported first (exit 60). Curl accepts the key.
SUITEB192, which negotiates AES256, accepts it.

## Acceptance criteria

- [x] Curl ends that handshake with curl's exit code and text, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates.

## Notes

- curl 8.24.0 on OpenSSL 3.5.10 also refuses an ECDHE share off the suite's curve (P-384 under AES128, P-256 under AES256) the same way; built Curl on Linux matched it in all eight cases measured.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 33f2686a aa16e487.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
