# ADR-1865: an id-RSASSA-PSS client key is read by hand and signs with the hash its parameters name

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-0301

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7170 (STD-597).

## Context

curl's OpenSSL build presents a `--cert` whose key is `id-RSASSA-PSS`, and accepts a TLS 1.2 server certificate with such a key. Curl gave exit 43
for the first, because `X509Certificate2` takes no such key from PEM, and exit 35 for the second with its hand-built client, because that client's RSA suites took only `rsaEncryption` certificates.

Measured on 2026-12-23 with curl 8.24.0 on OpenSSL 3.5.10, TLS 1.2 and 1.3 alike: a key without parameters signs `rsa_pss_pss_sha256`; one whose
parameters name SHA-512 signs `rsa_pss_pss_sha512`; one whose MGF1 hash alone is SHA-1 signs `rsa_pss_pss_sha256`; one whose parameters name SHA-1 has
no scheme and presents no certificate; another key pair's key is exit 43. A server that picks an RSA key exchange with such a certificate is exit 35.

## Decision

- `HandBuiltPrivateKeyReader` also reads `id-RSASSA-PSS` keys, on every platform: the PKCS #8 private key is an `RSAPrivateKey`, checked against
  the certificate's public key.
- The algorithm's parameters may be absent, and the key then signs with any hash. When present they restrict it to their hash; ones that cannot
  be read make the key unusable (exit 43).
- `Tls12ClientHandshake` accepts an `id-RSASSA-PSS` server certificate for the ECDHE and DHE suites that RSA authenticates. The RSA key exchange stays refused.

## Consequences

- The parameters' least salt length is not enforced: curl refuses to sign when it is longer than TLS's salt (exit 35), and Curl signs.
- A PKCS #12 file still goes to the BCL's loader (ADR-0301).
- Curl's Linux build was compared with curl 8.24.0 against the same servers: every form above gives curl's exit code, but the key whose MGF1 hash alone is
  SHA-1, whose signature the server refuses (BL-7264).
