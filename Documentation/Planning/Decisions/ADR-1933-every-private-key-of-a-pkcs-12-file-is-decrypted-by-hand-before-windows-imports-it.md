# ADR-1933: every private key of a PKCS#12 file is decrypted and read by hand before Windows' own import gets it

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1893, ADR-1915, ADR-1932

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7352.

## Context

`X509CertificateLoader` decrypts the keys of a PKCS#12 file itself. It hands a key that does not decrypt, still encrypted, to Windows'
own `PFXImportCertStore`, and that import ends the process (0xC0000005 or 0xC0000374) for some of them. Whether it does depends on what the
bytes decrypt to. A key whose ciphertext is empty or no whole number of blocks throws an `ArgumentException` instead, which Curl reported as
exit 2. Measured on 2026-12-24, over TCP, with files whose MAC is right:

| Ciphertext of the key | curl 8.24.0, LibreSSL and OpenSSL | curl 8.23.0 of Windows, Schannel | Curl on Windows | Curl on Linux |
|---|---|---|---|---|
| Empty, 17 bytes under AES, 9 bytes under triple DES | exit 58 | exit 58 | exit 2 | exit 2 |
| 16 random bytes under AES, 8 zero bytes under triple DES | exit 58 | ends the process | ends the process | exit 58 |
| 16 or 32 zero bytes, 1232 random bytes under AES | exit 58 | exit 58 | exit 58 with these files; with others the process ended | exit 58 |

Schannel's message for them is `schannel: Failed to get certificate from file <file>, last error is 0x80092004`. It leaves out a key that does not
decrypt beside one that does, in either order. OpenSSL and LibreSSL read the first key alone.

## Decision

- For every library `ClientCertificateLoader` has the base class library check the MAC with the keys ignored. `Pkcs12Decryption` then writes
  the file again with every safe and key decrypted, and only that copy is loaded with its keys.
- A key is taken only when it decrypts to a `PrivateKeyInfo`: a version, an algorithm and an octet string.
- To match OpenSSL and LibreSSL, the first key is taken alone and must be usable. To match Schannel, each usable key is taken and the others are
  left out; a file whose keys are all unusable is exit 58 with Schannel's message.
- To match Schannel, a file under a cipher neither Windows nor the base class library has, such as Camellia, stays refused, as it was.
- PKCS#12's own schemes take an empty passphrase for a terminating null character or for nothing, depending on the tool. The base class
  library tries both, so `EncryptedPrivateKeyInfoDecryption` does too.

## Consequences

- No file a user names reaches Windows' own import with an encrypted key.
- Files that Windows' own import takes go on working, and those under PKCS#12's RC4 schemes, which Schannel takes and Curl refused, work too.
- On Linux, of a file with two keys the first is used, as curl does. Curl used the last certificate that had its key.
- Not matched: the reason OpenSSL and LibreSSL give for a ciphertext that is no whole number of blocks (`wrong final block length`).
