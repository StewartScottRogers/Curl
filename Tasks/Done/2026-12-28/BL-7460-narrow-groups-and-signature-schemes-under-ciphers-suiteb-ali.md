---
id: BL-7460
title: Narrow groups and signature schemes under --ciphers SUITEB aliases as OpenSSL's Suite B mode does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7460 — Narrow groups and signature schemes under --ciphers SUITEB aliases as OpenSSL's Suite B mode does

## Goal

With `--ciphers SUITEB128`, `SUITEB128ONLY` or `SUITEB192`, Curl's ClientHello offers the groups and signature schemes curl offers.

## Context

BL-7455 made these aliases select their suites only (ADR-0817, amendment of 2026-12-27); OpenSSL's Suite B mode also narrows the groups and signature schemes. Measure with curl 8.24.0 on OpenSSL 3.5.10 by the ClientHello it sends. Start in `OpenSslCipherString` and `CurvesAndSignatureAlgorithms`.

## Acceptance criteria

- [x] For each of the three aliases, the suites, groups and signature schemes in Curl's ClientHello match those measured from curl 8.24.0, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Commit `feat(tls): BL-7378, BL-7310, BL-7460`, amendment to ADR-0817 (`OpenSslSuiteB`). Over TCP only; OpenSSL's Suite B checks of the server's certificate chain are not done.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 88fd8323 aa16e487.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
