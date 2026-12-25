# ADR-1923: Over HTTP/3 on Windows, --curves is read as LibreSSL reads it

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7322)
- Amends: [ADR-0144](ADR-0144-http-3-is-hand-built-over-a-hand-built-quic-and-http3-races-tcp-as-curls-ngtcp2-build-does.md) (the Windows ClientHello's groups) and
  [ADR-0284](ADR-0284-curves-and-sigalgs-read-openssl-3-5-lists-and-fail-as-the-applying-build.md) (decision 1, one syntax everywhere)

## Context

HTTP/3 on Windows matches curl.se's official build. Its curl 8.24.0 (LibreSSL 4.4.1, ngtcp2 1.26.0) was measured on 2026-12-24 with `--http3-only`
against a UDP socket that decrypts the Initials:

| `--curves` | `supported_groups` | `key_share` |
| --- | --- | --- |
| none | 11ec 001d 0017 0018 0019 | 11ec (1216 bytes), 001d |
| `X25519MLKEM768` | 11ec | 11ec |
| `X25519:X25519MLKEM768` | 001d 11ec | 001d 11ec |
| `P-256:P-384:X25519` | 0017 0018 001d | 0017 0018 |
| `X25519:X25519` | 001d 001d | 001d 001d |

- The first two groups of the list each get a key share. OpenSSL sends one, or those marked `*`.
- Names keep their case: `X25519`, `X25519MLKEM768`, `P-256`, `prime256v1`, `P-384`, `secp384r1`, `P-521`, `secp521r1`.
- These are exit 59 `Could not use specified SSL cipher`: `x25519`, `secp256r1`, `X448`, `ffdhe2048`, `MLKEM768`, `SecP256r1MLKEM768`, `DEFAULT`, an empty
  entry, and OpenSSL's `?`, `*`, `-` and `/`.

ADR-0284 found that LibreSSL 4.2.1 refused `X25519MLKEM768`; 4.4.1 takes it. It chose OpenSSL's syntax on Windows because the
option also reached TCP there. Since ADR-0874 it does not: on Windows only HTTP/3 reads `--curves`.

## Decision

- `ClientHelloProfile.LibreSsl` offers the five groups and the two key shares, and `QuicClientSettings.CreateLibreSslTlsSettings` takes them from it.
- `LibreSslGroupList` reads `--curves` for HTTP/3 in the Windows build, by the rules above. The OpenSSL build keeps `OpenSslGroupList`.

## Consequences

- A server that takes only X25519MLKEM768 answers Curl on Windows as it answers curl. The hello fills two Initial datagrams, as curl's does.
- A list written for OpenSSL that the Windows curl refuses is now refused by Curl on Windows too.
- LibreSSL also takes the brainpool curves, `secp256k1` and `P-224` for a TLS 1.3 key share, and names more curves without one. Curl refused those names
  with exit 59 until ADR-1945 took them (BL-7330).

## Alternatives considered

- **Keep OpenSSL's reading and only add the second key share.** The accepted names would still differ from curl's. Rejected.
