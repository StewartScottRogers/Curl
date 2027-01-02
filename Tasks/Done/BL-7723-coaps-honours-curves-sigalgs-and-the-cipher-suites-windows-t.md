---
id: BL-7723
title: coaps honours --curves, --sigalgs and the cipher suites Windows turns off
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap, Transfer/Networking, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/OwnHandshakeTerms.cs]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7723 — coaps honours --curves, --sigalgs and the cipher suites Windows turns off

## Goal

A `coaps` handshake offers nothing that `--curves`, `--sigalgs` or an administrator's Windows cipher settings rule out.

## Context

Found while fixing BL-7714. `OwnTls12HandshakeTerms` (ADR-2054) gives `coaps` only the version range, the `--ciphers` suites and the client certificate. `DtlsClientHello` always offers secp256r1 and the schemes of `DtlsServerKeyExchangeSignature`. Read from the code, not measured.

## Acceptance criteria

- [x] In the OpenSSL build, `--curves` without P-256, and `--sigalgs` naming none of the schemes `coaps` verifies, fail the transfer before anything is sent.
- [x] A suite Windows' settings turn off is not offered by `coaps` in the Schannel build.
- [x] Focused unit tests pin each.

## Notes

- Commits bdba3c2d89, 28aea01aa6.

- `OwnHandshakeTerms` now carries the groups and signature schemes the options leave; `DtlsOffer` offers only those `coaps` runs, and `KeepToWindows` drops the suites Windows turns off (ADR-2065). Networking 8672 passed (42 skipped), Coap 394, Protocol.Abstractions 2257 (14 skipped).

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: ec651c45 8d4e16ce 278e267a.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
