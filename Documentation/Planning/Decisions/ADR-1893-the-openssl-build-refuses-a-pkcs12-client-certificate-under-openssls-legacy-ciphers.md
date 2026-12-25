# ADR-1893: the OpenSSL build refuses a PKCS#12 client certificate under OpenSSL's legacy ciphers

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1891

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7305.

## Context

OpenSSL 3 keeps RC2, RC4, single DES, Blowfish and CAST5 in a provider that curl does not load, so curl cannot read a `--cert-type P12` file
encrypted with one. The BCL reads several of them, and Curl used such a file.

Measured on 2026-12-24 against `openssl s_server -Verify 3`, TLS 1.2 and 1.3 alike, with RSA, RSASSA-PSS and EC keys. The Linux results are the
same for curl 8.24.0 on OpenSSL 3.5.10 and on OpenSSL 4.1.1; the Windows ones are the official build's (LibreSSL).

| File | curl on Linux | curl on Windows |
| --- | --- | --- |
| A certificate and no key, or a key and no certificate | exit 58, `could not load PKCS12 client certificate, ... passed a null parameter` | exit 58, the same in LibreSSL's words |
| Its key, or its certificates, under PBES2 with RC2, DES, Blowfish or CAST5, or under a PKCS #5 or PKCS#12 scheme with RC2, RC4 or DES | exit 58, `could not parse PKCS12 file, check password, OpenSSL error error:0308010C:digital envelope routines::unsupported` | exit 0 |
| The same with a wrong passphrase | exit 58, `... mac verify failure` | exit 58, `... mac verify failure` |

## Decision

- A PKCS#12 file that gives no certificate with its private key is exit 58 with curl's text, whichever library is matched.
- When OpenSSL is matched, `Pkcs12LegacyEncryption` reads the names of the schemes a file uses, without decrypting. If OpenSSL would need one of its legacy
  provider's, the file is refused once the BCL has checked its MAC, since curl reports a wrong passphrase first. Each scheme in the list was measured.
- LibreSSL (`ClientCertificateLibrary.LibreSsl`) and Schannel still read these files through the BCL.

## Consequences

- A key under such a scheme inside a safe that is itself encrypted by another is not noticed, and Curl then uses a file curl refuses. No tool is
  known to write one.
- An RSASSA-PSS, Ed25519, Ed448 or ML-DSA key under a legacy cipher is still refused where LibreSSL is matched: the hand-built reader has none of them.
