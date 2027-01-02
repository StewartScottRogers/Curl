---
id: BL-7738
title: coaps fails --engine and sends the issuer of --cert found in --cacert, as https does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-02
completed:
---
# BL-7738 — coaps fails --engine and sends the issuer of --cert found in --cacert, as https does

## Goal

`coaps` ends with exit 53 or 66 under `--engine` in the OpenSSL build, and sends the issuers of `--cert` that `--cacert` holds there.

## Context

Found while fixing BL-7724. `HandBuiltTlsProvider.TermsOfOwnTls12Handshake` calls neither `OpenSslEngineLoad.Failure` nor `ServerCertificateVerification.WithIssuerFromItsAnchors`, which the QUIC terms do. Read from the code, not measured.

## Acceptance criteria

- [ ] Focused unit tests pin both for `TermsOfOwnTls12Handshake` in `Curl.Networking.UnitTests`.

## Notes

## Log

- 2027-01-02: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 2cfb9923.
