# ADR-1934: an encrypted `--key` is decrypted by hand, under the ciphers of the library matched

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0354, ADR-1932

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7331.

## Context

Curl decrypted an `ENCRYPTED PRIVATE KEY` block by hand only for the keys the base class library cannot hold (ADR-0354), and gave an RSA
or EC key to `X509Certificate2.CreateFromEncryptedPem`. Measured on 2026-12-24 with keys `openssl pkcs8 -topk8` wrote:

| The key is under | curl on Linux (OpenSSL) | curl on Windows, HTTP/3 (LibreSSL) | Curl before |
|---|---|---|---|
| AES in CBC mode, triple DES | used | used | used |
| AES in ECB, CFB or OFB mode, Camellia or SM4 in CBC or ECB mode | used | used | exit 43 |
| ARIA, and Camellia or SM4 in CTR mode | used | exit 43 | exit 43 |
| DES, RC2, and the PKCS#5 and PKCS#12 schemes with them | exit 43 | used | used |
| Blowfish, CAST5, and PKCS#12's RC4 schemes | exit 43 | used | exit 43 |

## Decision

- `ClientCertificateLoader` decrypts every encrypted PKCS #8 key by hand, `EncryptedPrivateKeyInfoDecryption.DecryptAs`, and gives the
  base class library the plain key.
- The library matched decides which schemes are taken, as for a PKCS#12 file: OpenSSL has no legacy ones (ADR-1893), and LibreSSL has
  them but no ARIA, CTR mode or key wrap (ADR-1932). This holds for the hand-read keys of ADR-0354 too.

## Consequences

- On Linux and macOS an RSA or EC key under DES, RC2 or PBES1 is refused with exit 43, as curl refuses it. It was used before.
- `-v` and the error text do not change: every key that cannot be used is `unable to set private key file: '<file>' type PEM`.
- Not matched: LibreSSL also uses a key under DES in CFB mode, and Curl refuses it.
