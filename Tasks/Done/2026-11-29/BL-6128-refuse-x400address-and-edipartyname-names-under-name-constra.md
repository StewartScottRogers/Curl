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
completed: 2026-11-28
---
# BL-6128 — Refuse x400Address and ediPartyName names under name constraints below an intermediate anchor

## Goal

A server certificate with an x400Address or ediPartyName alternative name below a name-constrained non-self-signed `--cacert` anchor is refused as the platform's curl refuses it.

## Context

Found by BL-6107 (ADR-1487), the same gap as registeredID: `ConstrainedNameTags` and `SchannelAlternativeNameTags` in `Curl.Networking.UnitLibrary/CertificateNameConstraints.cs` lack the tags `[3]` and `[5]` (both constructed), so both are skipped. Measured on Windows with `X509Chain` (root-anchored, constraint of the same kind excluded): `HasNotSupportedNameConstraint`; `openssl verify` 3.5.9: error 51. Not yet measured: constraints of other kinds only, and a permitted subtree.

## Acceptance criteria

- [x] The Schannel build answers each such name under name constraints with the trust error mask CryptoAPI reports, and the OpenSSL build with the verify result `openssl verify` reports, both measured and recorded under Notes.
- [x] Unit tests in `Curl.Networking.UnitTests` pin both builds' answers.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

Measured 2026-11-28 on Windows: root -> intermediate carrying the constraints -> leaf with `DNS:localhost`
and the name; CryptoAPI through `X509Chain` (custom root trust, no revocation), and `openssl verify` 3.5.9
on the same certificates. x400Address (organization-name) and ediPartyName (partyName) answered alike:

| Constraints | Leaf also holds | CryptoAPI | OpenSSL |
| --- | --- | --- | --- |
| same kind excluded, same or other value | the name | 0x1000 | error 51 |
| same kind permitted, same or other value | the name | 0x1000 | error 51 |
| same kind, excluded or permitted | no such name | 0 | OK |
| DNS permitted only, or an unrelated DNS excluded | the name | 0x1000 | OK |
| the other of the two kinds excluded | the name | 0x1000 | OK |
| same kind excluded + `DNS:localhost` excluded | the name | 0x9000 | error 48 |
| `DNS:other.test` permitted + same kind excluded | the name | 0x5000 | error 47 |
| `DNS:localhost` excluded only | the name | 0x9000 | error 48 |

An empty ORAddress (`A3 02 30 00`) under a DNS permitted subtree: 0x1000, OK.

Curl itself was not rerun: ADR-1487 measured that its Schannel build prints CryptoAPI's whole mask.
Decision in ADR-1494. `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: c0e02e64 68db1e12 3d836d5e.
- 2026-11-28: Doing -> Done. x400Address and ediPartyName names under name constraints are refused as each build refuses them (ADR-1494)
