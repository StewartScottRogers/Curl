---
id: BL-7734
title: coaps checks --cert-status on its own DTLS handshake
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary/OwnTls12HandshakeTerms.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7734 — coaps checks --cert-status on its own DTLS handshake

## Goal

coaps:// with --cert-status asks the server for a stapled OCSP response and ends with exit 91 unless it is good.

## Context

Found while fixing BL-7727 (ADR-2061). Read from the code, not measured: the Coap library has no mention of `status_request` or OCSP, and `TermsOfOwnTls12Handshake` gives no judge of the response.

## Acceptance criteria

- [x] `coaps` with `--cert-status` against a server that staples nothing is exit 91 and sends no request.
- [x] A good stapled response lets the transfer go on.
- [x] Focused unit tests pin both.

## Notes

Commit 67b56f8ba4. Cause: `TermsOfOwnTls12Handshake` gave no judge and the DTLS client asked for no `status_request`. Both done (ADR-2063); the option property is renamed `RequiresCertificateStatusOfOwnHandshake`. Tests: `DtlsClientHandshakeTests` (no staple is exit 91 with no application data; a good one completes; unasked one fails), `OwnTls12HandshakeTermsTests`, `QuicTlsOptionsTests`. Verified against the in-memory DTLS server only; no real CoAPS server with stapling was measured.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8d97b91c 888c4033 4dcb4cdd.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
