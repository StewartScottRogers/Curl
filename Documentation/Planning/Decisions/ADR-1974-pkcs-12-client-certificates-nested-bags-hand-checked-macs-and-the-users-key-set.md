# ADR-1974: PKCS#12 client certificates: nested bags, a MAC checked by hand, and the user's key set

- **Status:** Accepted
- **Date:** 2026-12-26
- **Amends:** ADR-1933

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7372 to BL-7375 and BL-7378.

## Context

Measured on 2026-12-26 with curl 8.24.0 (OpenSSL 3.5 on Linux, LibreSSL over HTTP/3 on Windows) and the `curl.exe` of Windows
(8.23.0, Schannel):

| File | OpenSSL | LibreSSL | Schannel |
|---|---|---|---|
| A certificate and no key, or the key of another certificate | exit 58 | exit 58 | exit 58, `0x80092004` |
| The key inside a nested SafeContents bag | used | used | exit 58, `0x80092004` |
| A MAC of 400000 iterations | used | used | used |
| A passphrase with a character outside the basic multilingual plane | used | refused | used |
| An EC key with the local machine key set attribute (`openssl pkcs12 -LMK`) | used | used | used |

`X509CertificateLoader` refuses a MAC of more than 300000 iterations unless told not to, refuses the MAC of a surrogate pair on both
Windows and Linux although RFC 7292's derivation verifies it, and asks Windows for the machine's key set when a file does, which a
user without administrator rights cannot write.

## Decision

- The hand-made decryption (ADR-1933) writes the bags inside a bag beside it, so OpenSSL's and LibreSSL's paths find a nested key.
  Windows' path leaves a nested key out, and refuses any file whose certificate ends up without a key.
- The MAC is checked with no iteration limit. When the passphrase holds a surrogate pair, Curl checks the MAC itself
  (`Pkcs12MacCheck`, with `Curl.Cryptography`'s `Pkcs12KeyDerivation`), except where it matches LibreSSL.
- Keys are loaded into the user's key set (`X509KeyStorageFlags.UserKeySet`).

Also measured, with curl 8.24.0 on Linux (BL-7378): a key of another certificate is exit 58 even when both bags carry one
`localKeyID`, which the base class library pairs them by; an RSA key with a wrong `d`, `dP`, `dQ` or `qInv` is used (exit 0); one
with `d` and every CRT part wrong reaches the handshake, which fails (exit 56 under TLS 1.3, 35 under TLS 1.2). So Curl signs with the loaded key and verifies with
the certificate before it takes the pair, and recomputes an RSA key's wrong part from the others (`Pkcs12RsaKeyParts`).

## Consequences

A key with `d` and every CRT part wrong is recomputed from its primes and then signs with one byte of each signature flipped
(`SpoiledSignatureTlsSigningKey`), so the server refuses it as it refuses curl's (BL-7378, 2026-12-27). A key without both primes
to work from is exit 58 in Curl; curl was not measured with one.

A hand-checked MAC covers SHA-1, SHA-256, SHA-384 and SHA-512; a surrogate passphrase with another MAC hash stays refused.
