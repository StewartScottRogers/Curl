---
id: BL-7322
title: Offer X25519MLKEM768 in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/ClientHelloProfile.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientSettings.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7322 — Offer X25519MLKEM768 in the LibreSSL HTTP/3 ClientHello as curl 8.24.0 does

## Goal

On Windows the HTTP/3 ClientHello offers the groups and key shares curl 8.24.0 offers.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7260, with curl 8.24.0's official Windows build (LibreSSL 4.4.1) and `--http3-only`, the same in five hellos:

- `supported_groups` is `11ec 001d 0017 0018 0019`. Curl sends `001d 0017 0018 0019`.
- `key_share` holds a 1216-byte share for `11ec` (X25519MLKEM768), then one for `001d`. Curl sends only the second.

So a server that takes only the hybrid group works with curl and not with Curl, and a server that prefers it answers Curl with a HelloRetryRequest or another group. `Curl.Tls` has the key share already (`X25519MlKem768KeyShare`), used by the OpenSSL profile. The hello no longer fits one Initial datagram, so look at how curl splits it. ADR-0284 records that LibreSSL refuses `--curves X25519MLKEM768`; that was an older build, so measure it again.

## Acceptance criteria

- [ ] The two extensions of curl 8.24.0's hello are measured again and recorded in this task, with and without `--curves`.
- [ ] Unit tests pin the groups and key shares of the Windows build's HTTP/3 hello as curl's.
- [ ] Curl on Windows opens an HTTP/3 server that takes only X25519MLKEM768, as curl does.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ba4650f5 fa591c59 2c4cd4b5 c271975f.
