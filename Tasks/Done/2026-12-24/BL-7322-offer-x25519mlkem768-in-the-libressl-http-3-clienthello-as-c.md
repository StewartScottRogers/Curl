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
completed: 2026-12-24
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

- [x] The two extensions of curl 8.24.0's hello are measured again and recorded in this task, with and without `--curves`.
- [x] Unit tests pin the groups and key shares of the Windows build's HTTP/3 hello as curl's.
- [x] Curl on Windows opens an HTTP/3 server that takes only X25519MLKEM768, as curl does.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured on 2026-12-24, curl 8.24.0's official Windows build (LibreSSL 4.4.1), `--http3-only`, against a loopback UDP reader that decrypts the
Initials; the built Curl was run against the same reader afterwards and sent the same two extensions in every row:

| `--curves` | supported_groups | key_share |
| --- | --- | --- |
| none | 11ec 001d 0017 0018 0019 | 11ec (1216 bytes), 001d (32) |
| `X25519MLKEM768` | 11ec | 11ec |
| `X25519` | 001d | 001d |
| `X25519:X25519MLKEM768` | 001d 11ec | 001d, 11ec |
| `P-256:P-384:X25519` | 0017 0018 001d | 0017, 0018 |
| `X25519:X25519` | 001d 001d | 001d, 001d |
| `secp521r1` | 0019 | 0019 |
| `x25519`, `P-256,X25519`, `X448`, `?bogus` | exit 59, same message | |

- curl splits the 1464-byte default hello over two 1200-byte Initials, as Curl does; curl shuffles its CRYPTO frames and Curl does not.
- Live: nginx 1.31.11 (OpenSSL 3.5.10) with `ssl_ecdh_curve X25519MLKEM768`: curl and Curl both exit 0 on that group. The same for servers
  taking only X25519 or P-384.
- No new cryptography: `X25519MlKem768KeyShare` was there. New tests pin it with the ACVP ML-KEM-768 and RFC 7748 vectors; shares of the wrong
  length were already refused by tests.
- `--curves` over HTTP/3 on Windows is now read as LibreSSL reads it (ADR-1923). The names left out: BL-7330.
- Gates on 2026-12-24, `Curl.Tls`, `Curl.Quic` and `Curl.Networking` in one measurement: 0 failing members. Its first run stopped on
  `ExecuteAsync_Http3BothFailAfterTheTimeoutTcpFirst_...` (BL-7314, fixed since: it failed now and then on a busy computer); the Http tests passed when run again.
- Linux (`dotnet/sdk:10.0` container): seven `Curl.Networking` tests fail there with and without this change, five about Punycode hosts and two about SMTP
  UTF-8 mailboxes.
## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ba4650f5 fa591c59 2c4cd4b5 c271975f.
- 2026-12-24: Doing -> Done. CI run 51624847083 passed
