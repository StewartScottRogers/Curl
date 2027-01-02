---
id: BL-7724
title: webtransport and DNS over QUIC honour --engine and send the issuer of --cert found in --cacert
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7724 — webtransport and DNS over QUIC honour --engine and send the issuer of --cert found in --cacert

## Goal

A handler that runs its own QUIC handshake keeps to `--engine`, and presents the issuers of `--cert` found in `--cacert`, as `--http3` does.

## Context

Found while fixing BL-7721. `QuicTlsOptions.TermsOfOwnHandshake` (ADR-2057) leaves out two things `QuicDialer` does for `--http3`: `OpenSslEngineLoad.Failure` and `ServerCertificateVerification.WithIssuer` (ADR-1735, OpenSSL build). Read from the code, not measured. BL-7723 is the `coaps` counterpart.

## Acceptance criteria

- [x] `--engine` with an engine that does not load fails both, as `--http3` fails.
- [x] In the OpenSSL build the certificate goes with the issuer `--cacert` holds.
- [x] Focused unit tests pin each.

## Notes

- Commits 34cd2dd4f5, 28aea01aa6.

- `QuicTlsOptions.TermsOfOwnHandshake` now fails `--engine` first and completes the `--cert` chain through `ServerCertificateVerification.WithIssuerFromItsAnchors`. Networking unit tests 8678 passed, 42 skipped.
- `coaps` has the same `--engine` gap and is filed apart.

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: ac7882d3 78da8fa5 278e267a.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
