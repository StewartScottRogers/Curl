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
completed:
---
# BL-7734 — coaps checks --cert-status on its own DTLS handshake

## Goal

coaps:// with --cert-status asks the server for a stapled OCSP response and ends with exit 91 unless it is good.

## Context

Found while fixing BL-7727 (ADR-2061). Read from the code, not measured: the Coap library has no mention of `status_request` or OCSP, and `TermsOfOwnTls12Handshake` gives no judge of the response.

## Acceptance criteria

- [ ] `coaps` with `--cert-status` against a server that staples nothing is exit 91 and sends no request.
- [ ] A good stapled response lets the transfer go on.
- [ ] Focused unit tests pin both.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8d97b91c 888c4033 4dcb4cdd.
