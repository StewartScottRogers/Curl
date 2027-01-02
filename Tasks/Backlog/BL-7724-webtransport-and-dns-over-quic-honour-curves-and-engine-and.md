---
id: BL-7724
title: webtransport and DNS over QUIC honour --engine and send the issuer of --cert found in --cacert
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicTlsOptions.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/OwnHandshakeTerms.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeUnderTerms.cs]
requirement: none
created: 2027-01-01
completed:
---
# BL-7724 — webtransport and DNS over QUIC honour --engine and send the issuer of --cert found in --cacert

## Goal

A handler that runs its own QUIC handshake keeps to `--engine`, and presents the issuers of `--cert` found in `--cacert`, as `--http3` does.

## Context

Found while fixing BL-7721. `QuicTlsOptions.TermsOfOwnHandshake` (ADR-2057) leaves out two things `QuicDialer` does for `--http3`: `OpenSslEngineLoad.Failure` and `ServerCertificateVerification.WithIssuer` (ADR-1735, OpenSSL build). Read from the code, not measured. BL-7723 is the `coaps` counterpart.

## Acceptance criteria

- [ ] `--engine` with an engine that does not load fails both, as `--http3` fails.
- [ ] In the OpenSSL build the certificate goes with the issuer `--cacert` holds.
- [ ] Focused unit tests pin each.

## Notes

## Log

- 2027-01-01: Created.
