---
id: BL-7330
title: Take the other group names LibreSSL takes in --curves over HTTP/3 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/LibreSslGroupList.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7330 — Take the other group names LibreSSL takes in --curves over HTTP/3 on Windows

## Goal

Over HTTP/3 on Windows, Curl takes every `--curves` name curl 8.24.0 takes, and exits as curl does for the names LibreSSL knows but cannot use.

## Context

Found in BL-7322 (ADR-1923, "Consequences"). Measured on 2026-12-24, curl 8.24.0's official Windows build (LibreSSL 4.4.1), `--http3-only`:

- Taken, each with a key share: `secp256k1` (0016), `P-224` and `secp224r1` (0015), `brainpoolP256r1`, `brainpoolP384r1` and `brainpoolP512r1` (001a to 001c).
- Exit 55, not 59: `B-571`, `sect571r1`, `K-283`, `sect163k1`, `secp160r1`, `secp192k1`, `prime192v1`, `P-192`. Its message was not kept: measure it again.

Curl refuses all of them with exit 59. `Curl.Tls` has no key share for these curves yet. TLS 1.3 servers do not choose these groups by default.

## Acceptance criteria

- [x] Unit tests pin the groups, key shares, exit code and message for each name above as measured of curl.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

**Measured** on 2026-12-24, curl 8.24.0's official Windows build (LibreSSL 4.4.1), `-sS -k --http3-only --curves <list>` against a UDP listener on this computer, the
ClientHello decrypted. Alone means the only name; later means after `X25519:P-256`.

| Names | Group | Alone | Later |
| --- | --- | --- | --- |
| `sect163k1` `K-163`, `sect163r1`, `sect163r2` `B-163`, `sect193r1`, `sect193r2` | 0001 to 0005 | exit 55 | offered, no share |
| `sect233k1` `K-233`, `sect233r1` `B-233`, `sect239k1`, `sect283k1` `K-283`, `sect283r1` `B-283` | 0006 to 000a | exit 55 | offered, no share |
| `sect409k1` `K-409`, `sect409r1` `B-409`, `sect571k1` `K-571`, `sect571r1` `B-571` | 000b to 000e | exit 55 | offered, no share |
| `secp160k1`, `secp160r1`, `secp160r2`, `secp192k1`, `prime192v1` `P-192` | 000f to 0013 | exit 55 | offered, no share |
| `secp224k1` | 0014 | share of 57 bytes | offered |
| `secp224r1` `P-224` | 0015 | share of 57 bytes | offered |
| `secp256k1` | 0016 | share of 65 bytes | offered |
| `brainpoolP256r1`, `brainpoolP384r1`, `brainpoolP512r1` | 001a to 001c | shares of 65, 97 and 129 bytes | offered |

- Exit 55 comes when either of the first two groups has no share: `Failed to connect to <host>:<port> after <n> ms: Failed sending data to the peer`, and nothing is sent. With
  `-v`, before it: `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE`, then `QUIC connect to <address> port <port> failed: Failed sending data to the peer`.
- Names LibreSSL does not know give exit 59, among them `secp192r1`, `secp256r1`, `K-256`, `brainpoolP256t1`, `brainpoolP256r1tls13`, `X448`, `sm2` and any name in another case.
- **Compared after the change:** 106 `--curves` values (61 with the name third or refused, 45 alone or paired), Curl on Windows against curl: the same groups, share lengths, exit
  codes and messages in every one, and the same `-v` lines for `B-571`.
- **Not done:** no handshake with a real server on these groups; no TLS 1.3 server that takes them was at hand. The handshakes are tested against `Curl.Tls`'s own test server, with and
  without a HelloRetryRequest, and the three SEC curves against answers from OpenSSL 3.0.13. macOS was not tested; its cryptography is believed, not checked, to lack those
  curves, so their tests skip it.
- Found while testing and fixed before the commit: Curl left out the `QUIC connect to` line for every exit 55, and `QuicDialer.PrepareTls` had gone over the complexity limit.
- `KeyShareTests` used group 0016 as one no share can be made for; it uses 0013 now. That OpenSSL's TLS 1.3 path still refuses 0016 stays pinned.
- Gates, on Windows: Tls 0 failing members, Quic 0, Networking 3, none changed here and all three failing before this task: `DohDnsResolver.ForwardsThroughProxy`,
  `TcpConnector.DialerFor` and a lambda in `ConnectionCache.CloseIdleToMakeRoomAsync`.
- `dotnet format` is clean on the changed lines. It reports six errors on lines of `Curl.Networking.UnitLibrary` this task did not change (`QuicDialer.TimedOut`,
  `TcpConnector.Multiplexed.cs`, `CapsuleDatagramChannel.cs`, `HandBuiltCertificateVerifier.cs`, `OpenSslCommonNameRefusal.cs`).
- Tests on the pushed commit `99a4f7f455`, none failed. Windows: Tls 1675, Quic 558, Networking 7565, Conformance 4713, Console 4020. Linux: Tls 1675, Networking 7528.
- Follow-up filed: BL-7367 (the text for a missing `--cert` file).

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 867ef5f6 c271975f.
- 2026-12-24: Doing -> Done. CI run 51723002546 passed
