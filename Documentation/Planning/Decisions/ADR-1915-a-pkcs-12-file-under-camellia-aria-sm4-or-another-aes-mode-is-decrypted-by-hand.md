# ADR-1915: a PKCS#12 file under Camellia, ARIA, SM4 or another AES mode is decrypted by hand

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1893

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7315.

## Context

curl's OpenSSL build opens a `--cert-type P12` file under any cipher of OpenSSL's default provider. The base class library's loader has
only AES in CBC mode and triple DES, so Curl took the others for a wrong passphrase. Measured on 2026-12-24 with curl 8.24.0 on OpenSSL
3.5.10 and 4.1.1, alike: every file `openssl pkcs12 -export` can write is used, for RSA, RSASSA-PSS, EC and Ed25519 keys. Those are AES in ECB,
CBC, CFB and OFB mode and with key wrap and padding; ARIA, Camellia and SM4 in the same modes and CTR; two-key triple DES in ECB mode; and
triple DES in CBC mode. A wrong passphrase is `mac verify failure` before anything is decrypted. IDEA and SEED, whose files OpenSSL's legacy
provider writes, are `unsupported`, as RC2 is.

## Decision

- `Pbes2Cipher` lists the ciphers. AES, its key wrap and triple DES come from the base class library, and ARIA and Camellia from
  `Curl.Cryptography`. SM4 is hand-built there, because the base class library has none: `Sm4`, pinned with the examples of its standard
  and constant-time as `Aria` is. `BlockCipherModes` holds the modes, pinned with the vectors of NIST SP 800-38A.
- For a file under a cipher the base class library's loader lacks, that loader first checks the MAC. `Pkcs12Decryption` then writes the file
  again without its encryption, and the loader reads that copy, which is zeroed afterwards.
- A scheme on no list is `unsupported`, once the passphrase is right, rather than a wrong passphrase.

## Consequences

- Files the base class library reads go the way they went.
- A private key of `--key` in an `ENCRYPTED PRIVATE KEY` block may be under these ciphers too when `HandBuiltPrivateKeyReader` reads it. An
  RSA or EC one is still the base class library's to decrypt (BL-7331).
- Without a MAC, a wrong passphrase is only found on decrypting. curl's `-v` text then depends on what the wrong key makes of the bytes; Curl
  prints `bad decrypt` for a cipher with padding and `wrong tag` for one without. The exit code is 58 in every case.
- A file altered by hand to name AES in GCM or CCM mode, AES key wrap without padding or an unknown PRF is exit 58 in both, but `-v` names
  another reason. No tool writes one.
- `openssl` leaves four stray bytes after the key wrap's identifier and reads past them, so `Pbes2Cipher` does too.
