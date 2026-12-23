# ADR-1783: The OpenSSL build offers only what reaches the security level --ciphers sets

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7075)
- Amends: [ADR-1684](ADR-1684-the-openssl-build-holds-the-servers-chain-to-openssls-security-level.md), whose level reached certificates only, and
  [ADR-0154](ADR-0154-the-tls-1-2-client-handshake-refuses-legacy-renegotiation-ignores-hello-request-and-matches-openssls-alerts.md), point 4

## Context

OpenSSL also holds what it offers to the level. Measured on 2026-12-23 with curl 8.24.0 on OpenSSL 4.1.1 (Linux), the ClientHello at each
`DEFAULT@SECLEVEL=<n>` and handshakes with `openssl s_server`. The highest level each is offered at:

| Level | Suites | Groups | Signature schemes |
|---|---|---|---|
| 2 | static RSA key exchange | ffdhe2048 | SHA-224 |
| 3 | 128-bit ciphers, SHA-1 MACs | X25519, P-256, brainpool 256, ffdhe3072 to 6144, MLKEM512 | SHA-256, Ed25519, ML-DSA-44 |
| 4 | | X448, P-384, brainpool 384, ffdhe8192, MLKEM768, X25519MLKEM768, SecP256r1MLKEM768 | SHA-384, Ed448, ML-DSA-65 |
| 5 | 256-bit ciphers with a SHA-2 MAC or an AEAD | P-521, brainpool 512, MLKEM1024, SecP384r1MLKEM1024 | SHA-512, ML-DSA-87 |

Nothing left ends the handshake with exit 35 before a ClientHello:

| What is left out | Error |
|---|---|
| Every suite under `--tls-max 1.2`, or every TLS 1.3 suite otherwise | `no ciphers available` |
| Every TLS 1.3 group | `no suitable groups`; under `--tls-max 1.2` the hello goes without groups |
| Every signature scheme | `no suitable signature algorithm`; under `--tls-max 1.2` `no ciphers available` |
| The groups a key share is sent for, as with the default groups at level 5 | `no suitable key share` |

Groups are cut before the first of a `--curves` list gets its key share, so `X25519MLKEM768:X25519:P-521` works at level 5.

The smallest DHE prime a TLS 1.2 server may choose, in bits: 1024 at levels 0 and 1, 2048 at 2, 3072 at 3, 7680 at 4 and 15360 at 5. A
smaller one is exit 35, `error:0A00018A:SSL routines::dh key too small`, and `-v` prints no `SSL connection using` line for it.

An IANA suite name is a word like any other: `@SECLEVEL=`, `@STRENGTH` and `+` may follow it, and it may follow `+`.

## Decision

- `OfferedSecurityLevel` holds the table. `HandBuiltTlsProvider` cuts the suites by it, `CurvesAndSignatureAlgorithms` the groups and
  schemes, and `Tls12ClientSettings.MinimumDhPrimeBits` carries the DHE limit.
- `SslStream` cannot be told a level for these, so in the OpenSSL build an `@SECLEVEL=` other than 2 runs on the hand-built client.
- `OpenSslCipherString` reads IANA names where it reads aliases.
- The Schannel build and HTTP/3 are as before: Schannel has no level, and curl hands a QUIC handshake no cipher list.

## Consequences

- At level 4 a P-256, Ed25519 or ML-DSA-44 server certificate is exit 35, as the server finds no scheme, where it was exit 60.
- The hand-built client refuses a DHE prime of 1024 to 2047 bits at the default level, as curl does. It accepted one before.
- At level 0 OpenSSL also offers SHA-1 schemes. Curl's hello does not, so `--sigalgs RSA+SHA1` at `@SECLEVEL=0 --tls-max 1.2` is still exit 35
  where curl connects.
