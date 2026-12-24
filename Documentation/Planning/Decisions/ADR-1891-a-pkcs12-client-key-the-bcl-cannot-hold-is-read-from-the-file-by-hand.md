# ADR-1891: a PKCS#12 client key the BCL cannot hold is read from the file by hand

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0301, ADR-0354 and ADR-1865

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7257.

## Context

The BCL's PKCS#12 loader refuses a file whose private key is `id-RSASSA-PSS`, Ed25519, Ed448 or ML-DSA, so a `--cert-type P12` file with one
gave exit 58, `could not parse PKCS12 file, check password`, though the same key in a PEM file worked.

Measured on 2026-12-24 with curl 8.24.0 on OpenSSL 3.5.10 against `openssl s_server -Verify 3`, TLS 1.2 and 1.3:

| File | curl |
| --- | --- |
| An `id-RSASSA-PSS`, Ed25519 or Ed448 key, encrypted by PBES2, by PKCS#12's triple DES or not at all, with a MAC, a PBMAC1 or none | exit 0 |
| An ML-DSA key | exit 0 with TLS 1.3; exit 35 with TLS 1.2, which has no scheme for it |
| A key that asks for a longer salt than its hash | exit 35, as from a PEM file (ADR-1889) |
| A wrong passphrase, or none | exit 58, `could not parse PKCS12 file, check password, ... mac verify failure` |
| A key and no certificate of it | exit 58, `could not load PKCS12 client certificate, ... passed a null parameter` |

## Decision

- The BCL still opens the file, checks its MAC and passphrase, and gives its certificates, with their keys left out.
- When one of those certificates has a key `HandBuiltPrivateKeyReader` reads, `Pkcs12FirstPrivateKey` finds the file's first private key, the one
  `PKCS12_parse` uses. If that is such a key, the client's certificate is the one it belongs to, and the others are sent after it. Any other file
  loads through the BCL as before.
- `EncryptedPrivateKeyInfoDecryption` also takes PKCS#12's SHA-1 schemes with triple DES, whose key derivation (RFC 7292 appendix B.2) is
  `Curl.Cryptography`'s `Pkcs12KeyDerivation`: the BCL runs it only inside its own import. PKCS#12's RC2 and RC4 schemes are refused, as curl refuses them.

## Consequences

- An encrypted PEM key under PKCS#12's triple DES schemes is read too when its type is one `HandBuiltPrivateKeyReader` reads.
- Curl also loads these files where curl's Windows build dials HTTP/3 with LibreSSL, whose answer was not measured.
- A file whose MAC the BCL cannot check still fails with exit 58.
