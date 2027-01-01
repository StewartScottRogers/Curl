---
id: BL-7723
title: coaps honours --curves, --sigalgs and the cipher suites Windows turns off
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap, Transfer/Networking/Curl.Networking.UnitLibrary/OwnTls12HandshakeTerms.cs]
requirement: none
created: 2027-01-01
completed:
---
# BL-7723 — coaps honours --curves, --sigalgs and the cipher suites Windows turns off

## Goal

A `coaps` handshake offers nothing that `--curves`, `--sigalgs` or an administrator's Windows cipher settings rule out.

## Context

Found while fixing BL-7714. `OwnTls12HandshakeTerms` (ADR-2054) gives `coaps` only the version range, the `--ciphers` suites and the client certificate. `DtlsClientHello` always offers secp256r1 and the schemes of `DtlsServerKeyExchangeSignature`. Read from the code, not measured.

## Acceptance criteria

- [ ] In the OpenSSL build, `--curves` without P-256, and `--sigalgs` naming none of the schemes `coaps` verifies, fail the transfer before anything is sent.
- [ ] A suite Windows' settings turn off is not offered by `coaps` in the Schannel build.
- [ ] Focused unit tests pin each.

## Notes

## Log

- 2027-01-01: Created.
