---
id: BL-6128
title: Refuse x400Address and ediPartyName names under name constraints below an intermediate anchor
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitLibrary/CertificateNameConstraints.cs, Curl.Networking.UnitTests/ServerCertificateVerificationTests.NameConstraints.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6128 — Refuse x400Address and ediPartyName names under name constraints below an intermediate anchor

## Goal

A server certificate with an x400Address or ediPartyName alternative name below a name-constrained non-self-signed `--cacert` anchor is refused as the platform's curl refuses it.

## Context

Found by BL-6107 (ADR-1487), the same gap as registeredID: `ConstrainedNameTags` and `SchannelAlternativeNameTags` in `Curl.Networking.UnitLibrary/CertificateNameConstraints.cs` lack the tags `[3]` and `[5]` (both constructed), so both are skipped. Measured on Windows with `X509Chain` (root-anchored, constraint of the same kind excluded): `HasNotSupportedNameConstraint`; `openssl verify` 3.5.9: error 51. Not yet measured: constraints of other kinds only, and a permitted subtree.

## Acceptance criteria

- [ ] The Schannel build answers each such name under name constraints with the trust error mask CryptoAPI reports, and the OpenSSL build with the verify result `openssl verify` reports, both measured and recorded under Notes.
- [ ] Unit tests in `Curl.Networking.UnitTests` pin both builds' answers.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: c0e02e64 68db1e12 3d836d5e.
