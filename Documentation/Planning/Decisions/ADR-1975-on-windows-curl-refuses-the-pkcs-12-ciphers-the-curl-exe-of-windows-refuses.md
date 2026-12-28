# ADR-1975: over TCP on Windows, Curl refuses the PKCS#12 ciphers the `curl.exe` of Windows refuses

- **Status:** Accepted
- **Date:** 2026-12-26
- **Amends:** ADR-1915, ADR-1933

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7376.

## Context

Curl decrypts a PKCS#12 file by hand, so it could open ciphers that Windows' own import cannot, and it loaded files the `curl.exe`
of Windows refuses. Measured on 2026-12-26 with that `curl.exe` (8.23.0, Schannel): it loads PKCS#12's own schemes (triple and
double DES, RC2, RC4) and PBES2 with AES-CBC. It refuses PBES1 and PBES2 with single DES, triple DES, RC2 or Camellia with
`schannel: Failed to import cert file <file>, last error is 0x80090020` when a certificate safe is under it, and `0x80090005` when
only the key is.

## Decision

Curl does the same: it is a drop-in replacement, and a script that fails with curl fails the same way here. A wrong passphrase is
still reported first, as `password is bad`. The OpenSSL and LibreSSL paths do not change.

## Consequences

A file that Curl on Windows loaded before, such as one under PBES2 with triple DES, is now refused over TCP, as with `curl.exe`.
