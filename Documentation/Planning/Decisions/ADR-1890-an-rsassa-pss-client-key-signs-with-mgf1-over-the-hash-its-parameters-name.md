# ADR-1890: an id-RSASSA-PSS client key signs with MGF1 over the hash its parameters name

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1865

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7264.

## Context

The parameters of an `id-RSASSA-PSS` key name a hash for the message and one for MGF1 (RFC 4055 section 3.1), and the two may differ. TLS says that
MGF1 uses the signature's hash (RFC 8446 section 4.2.3), but OpenSSL signs and verifies with the hash the key names. The BCL's `RSASignaturePadding.Pss`
always uses the signature's hash, so the server refused Curl's signature.

Measured on 2026-12-24 with curl 8.24.0 on OpenSSL 3.5.10 against `openssl s_server -Verify 3`, TLS 1.2 and 1.3 alike: a key held to SHA-256, SHA-384
or SHA-512 with any other of SHA-1, SHA-224, SHA-256, SHA-384 and SHA-512 for MGF1 gives exit 0, the server naming `rsa_pss_pss_sha256`, `_sha384` or
`_sha512`. So does one with SHA-512/224 or SHA-512/256 for MGF1.

## Decision

- `Curl.Cryptography` has `RsaPssSigning`, which makes the RSA-PSS encoding for any salt and MGF1 hash. `RsaCrtPrivateKey` alone touches the key:
  blinded, in constant time and with its result checked before it is released.
- `RsaTlsSigningKey` uses it only when the key's MGF1 hash is not the signature's. Every other RSA-PSS signature stays with the BCL.
- The parameters of a key may name SHA-224 (`RsaPssSignatureParameters.ReadOfKey`). Those of a revocation list's signature still may not.

## Consequences

- A key whose private parameters cannot be exported signs nothing by hand; one read from `--key` always can be.
- Amended on 2026-12-24 for BL-7307: a key may also name SHA-512/224 or SHA-512/256, which `Curl.Cryptography` now builds by hand. For MGF1 it signs
  with either. For the message no TLS signature scheme uses them, so no certificate is sent, and a server that asks for one ends the connection:
  exit 35 with TLS 1.2 and 56 with TLS 1.3, as curl 8.24.0 was measured to end.
