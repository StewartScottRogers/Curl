# ADR-1797: The OpenSSL build offers SHA-1 signature schemes at security level 0

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1783 (its last consequence)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7142.

## Context

Measured on Linux with curl 8.24.0 on OpenSSL 4.1.1 against `openssl s_server` 3.5.5:

- `--ciphers DEFAULT@SECLEVEL=0` offers `ecdsa_sha1` after `ecdsa_sha224`, `rsa_pkcs1_sha1` after `rsa_pkcs1_sha224` and `dsa_sha1` after
  `dsa_sha224`. Level 1, no level, and `--tlsv1.3` at level 0 offer none of them.
- A TLS 1.2 server that signs with RSA or ECDSA and SHA-1 is exit 0 at level 0 and exit 35 above it.
- `--sigalgs RSA+SHA1` is offered at level 0. Above it, and `DSA+SHA1` at any level, `--tls-max 1.2` is exit 35 `no ciphers available`.

## Decision

`OpenSslSignatureAlgorithmList` reads the SHA-1 schemes, and `CurvesAndSignatureAlgorithms` leaves them out above level 0, as it does every
scheme below the level. At level 0 it adds them to the default list. The QUIC hello keeps its own list, as QUIC carries TLS 1.3 only.

## Consequences

- A SHA-1 server signature is accepted only when the user asks for security level 0, as curl does.
- `--sigalgs DSA+SHA1 --tls-max 1.2` at level 0 sends a hello where curl says `no ciphers available`, as `DSA+SHA256` did before. Both are exit 35 (BL-7230).
