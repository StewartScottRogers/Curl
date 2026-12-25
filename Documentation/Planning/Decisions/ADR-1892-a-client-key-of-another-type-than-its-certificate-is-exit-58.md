# ADR-1892: a client key of another type than its certificate is exit 58

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0301

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7259.

## Context

Curl gave exit 43, `unable to set private key file`, for every `--key` that is not the `--cert` certificate's. OpenSSL keeps one certificate
and one key for each type of key. A key of another type goes to a place of its own, and curl's later check then finds no certificate beside it.
Only another key of the certificate's type is refused when it is set.

Measured on 2026-12-24 with curl 8.24.0 on OpenSSL 3.5.10, TLS 1.2 and 1.3 alike, for every ordered pair of RSA, RSASSA-PSS, EC, Ed25519,
Ed448, ML-DSA-44, ML-DSA-65 and DSA:

| Key | curl |
| --- | --- |
| Of another type | exit 58, `Private key does not match the certificate public key` |
| Another key of the same type, EC keys of two curves and RSASSA-PSS keys with other parameters included | exit 43, `unable to set private key file: '<name>' type PEM` |
| X25519, which signs nothing | exit 43, the same text |

curl's Windows build dials HTTP/3 with LibreSSL, which gives the same two answers (the text shows with `-v`) but knows only two types: RSA,
with RSASSA-PSS counted as RSA, and EC. A key of any other type is exit 43 there, and a certificate of any other type is refused itself.

## Decision

- `ClientPrivateKeyAlgorithm` reads the key's algorithm from the file, PEM or DER, encrypted or not, before the key is paired with the
  certificate. A key of another type than the certificate's is exit 58. The order matters: the BCL takes an `id-RSASSA-PSS` key for an RSA
  certificate with the same modulus, which curl refuses.
- The HTTP/3 dial of the build that matches Schannel tells the types apart as LibreSSL does, every other load as OpenSSL does.
- A key that cannot be read or decrypted keeps exit 43.

## Consequences

- A key file is decrypted twice when it is encrypted: once for its algorithm and once to load it.
- A LibreSSL dial still takes an Ed25519, Ed448 or ML-DSA certificate that curl refuses there.
