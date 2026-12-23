# ADR-1684: The OpenSSL build holds the server's chain to OpenSSL's security level

- Status: Accepted
- Date: 2026-12-22
- Decision: Decided by Claude under Stewart's delegation (BL-6975, STD-519)
- Relates to: [ADR-0817](ADR-0817-ciphers-is-expanded-as-an-openssl-cipher-string.md), [ADR-0941](ADR-0941-seclevel-zero-lifts-the-openssl-builds-legacy-ceiling.md), [ADR-1661](ADR-1661-the-openssl-build-refuses-an-unverified-server-chain-inside-the-handshake.md)

## Context

On Linux, Curl accepted a server certificate with a 1024-bit RSA key, one issued by a 1024-bit CA and one
signed over SHA-1. curl refuses each with exit 60, because OpenSSL checks every chain against the
connection's security level; .NET's chain engine does not. Measured on 2026-12-22 with curl 8.24.0 on
OpenSSL 3.5.10 (`curlimages/curl:8.24.0`) and 4.1.1 (`i81b4u/byo-curl:8.24.0-2026121601`), which agreed on
every row, against `openssl s_server -cipher ALL:@SECLEVEL=0`:

| Chain | Answer |
|-------|--------|
| 1024-bit server key | 66, `EE certificate key too weak`, even when the chain is untrusted or expired |
| 1024-bit RSA, P-192 or 1024-bit DSA issuer, the root included | 67, `CA certificate key too weak` |
| SHA-1 or MD5 signature on the server's certificate or an intermediate (RSA, RSA-PSS or ECDSA) | 68, `CA signature digest algorithm too weak` |
| SHA-1 signature on the trust anchor: a root, or an intermediate `--cacert` lists | accepted |
| SHA-1 signed server certificate that `--cacert` lists itself, sent alone | accepted; 68 when its issuer is sent too |
| SHA-224 signature; P-256, P-384, P-521, Ed25519, Ed448 and ML-DSA keys | accepted |
| Weak issuer or signature, and an untrusted chain (18, 20), a wrong purpose (26) or a non-CA issuer (79) | the latter |
| Weak signature, and an expired certificate, a broken name constraint or a wrong host name | 68 |

`--ciphers DEFAULT@SECLEVEL=<n>` moves the level: 0 accepts all of these, 1 accepts the 1024-bit keys but
not SHA-1, and 3 refuses a 2048-bit server key with 66. An HTTPS proxy gives the same answers from
`--proxy-ciphers` alone. Under `-k` the transfer goes on, and `%{ssl_verify_result}` is 66 for a weak server
key and the missing issuer's code (18, 19 or 20) for every other chain.

Three things narrow what sets the level:

- A command in the part of an element OpenSSL skips sets nothing: `DEFAULT@SECLEVEL=2@SECLEVEL=0`,
  `DEFAULT:FOO@SECLEVEL=0` and `DEFAULT@STRENGTH@SECLEVEL=0` leave the level at 2.
- Under `--tlsv1.3` curl hands OpenSSL no cipher list, so the level stays 2.
- An HTTP/3 connection gets no cipher list either: `DEFAULT@SECLEVEL=0` still refuses a 1024-bit key and
  `DEFAULT@SECLEVEL=3` still accepts a 2048-bit one.

## Decision

The OpenSSL build (Linux and macOS) checks the chain itself, in `ServerCertificateVerification.Judge`, which
every TLS client and HTTP/3 use:

- `OpenSslSecurityLevel` gives the level: 2, or what the last applied `@SECLEVEL=` command of `--ciphers` sets
  (`OpenSslCipherString.SecurityLevelIn`). `HandBuiltTlsProvider` reads its TLS 1.0 and 1.1 limits
  (ADR-0827, ADR-0941) from the same place.
- `CertificateSecurityLevel` gives the highest level a key and a signature reach. RSA keys go by the modulus
  sizes at which OpenSSL's estimate crosses each level (920, 1963, 2671, 6947 and 13914 bits, measured one bit
  either side), elliptic curves by half their order. A key or signature it does not know reaches level 0
  and is refused, as OpenSSL refuses one it cannot read.
- The check runs over the chain up to the trust anchor, in OpenSSL's order, and replaces every other verdict
  but those OpenSSL reaches first. Its refusal is worded and sent as every other refusal inside the handshake
  (ADR-1661): `SSL certificate problem: <text>`, with a `bad_certificate` alert from the hand-built client.

The Schannel build is held to no level: Windows' own policy judges the chain there, as it does for curl.

## Consequences

- A server or proxy with such a certificate now fails on Linux and macOS as with curl. `-k` or
  `@SECLEVEL=0` reaches it.
- The binary-field curves (`sect*`) are rated by the same rule but were not measured: OpenSSL in the
  measuring image is built without them.
- What is offered is held to the level too since [ADR-1783](ADR-1783-the-openssl-build-offers-only-what-reaches-the-security-level-ciphers-sets.md). A client certificate is ADR-1734's.
