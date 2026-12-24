# ADR-1932: the Windows build reads a PKCS#12 file over HTTP/3 as LibreSSL does

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1893, ADR-1915

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7316.

## Context

curl's Windows build dials HTTP/3 with LibreSSL. Curl read a `--cert-type P12` file there with the base class library's loader and printed
OpenSSL's messages. Measured on 2026-12-24 with the official curl 8.24.0 for Windows and `--http3-only`, with RSA, RSASSA-PSS and EC keys:

| The file | curl |
|---|---|
| Under AES, Camellia or SM4 in ECB, CBC, CFB or OFB mode, or two- or three-key triple DES | used |
| Under DES, RC2, Blowfish, CAST5 or IDEA in CBC mode, PBES1, or PKCS#12's own RC2 and RC4 schemes | used |
| Without a MAC, whatever the passphrase | exit 58, `mac absent` |
| With a PBMAC1, whatever the passphrase | exit 58, `unknown digest algorithm` |
| With a wrong passphrase | exit 58, `mac verify failure` |
| Under ARIA, Camellia in CTR mode, SEED, or AES key wrap | exit 58, `unsupported cipher` |
| Under SM4 in CTR mode | exit 58, `cipher parameter error` |
| Without a key, or without its certificate | exit 58, `passed a null parameter` |

## Decision

- For `ClientCertificateLibrary.LibreSsl`, `ClientCertificateLoader` judges the file in that order and with those messages, then reads it.
- Every file is decrypted as ADR-1915 does before the base class library's loader reads it. Windows' own import, which that loader calls,
  ends the process (access violation) when the MAC is right and the encrypted key is only 16 or 32 bytes that do not decrypt.
- The legacy schemes are added: `LegacyPasswordEncryption` for those that name their cipher themselves, and five more ciphers in `Pbes2Cipher`.
- DES and RC2 come from the base class library, and RC4, Blowfish and CAST5 from `Curl.Cryptography`. IDEA is hand-built there, because the
  base class library has none: `Idea`, pinned with published vectors.
- The legacy schemes are taken only when they are asked for. The OpenSSL build goes on refusing them (ADR-1893).

## Consequences

- A file older tools wrote works over HTTP/3 on Windows, as it does with curl.
- Schannel, over TCP, reads PKCS#12 files as before.
- Not matched: for a file altered by hand so that the MAC is right and the key does not decrypt, both exit 58 with the same message, but the
  reason `-v` prints differs. curl names the failure (`bad decrypt`, `wrong final block length` or `wrong tag`).
