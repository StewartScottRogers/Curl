# ADR-1912: the PBMAC1 of a PKCS#12 client certificate is checked by hand

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1891

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7306.

## Context

`openssl pkcs12 -export -pbmac1_pbkdf2` protects a PKCS#12 file with PBMAC1 (RFC 9579): an HMAC under a key PBKDF2 derives from the
passphrase. The BCL's PKCS#12 loader refuses such a file, so `--cert-type P12` was exit 58 where curl opens it.

Measured on 2026-12-24 with more than 80 files, the six of RFC 9579 among them, against `openssl s_server -Verify 3`, TLS 1.2 and 1.3 alike. curl 8.24.0 on OpenSSL 3.5.10 and on
OpenSSL 4.1.1 gave the same answer for each. Every failure is exit 58, `could not parse PKCS12 file, check password, OpenSSL error error:` and the text below.

| File | curl on Linux |
| --- | --- |
| HMAC with MD5, SHA-1, SHA-2 or SHA-3, SHA-512/224 and SHA-512/256 included, for the MAC or for PBKDF2 | exit 0 |
| A derived key of 20 to 64 bytes; no PBKDF2 hash named, which means SHA-1 | exit 0 |
| A key length outside that, or none | `11800072:PKCS12 routines::parse error` |
| A wrong passphrase, changed contents, a changed or cut MAC | `11800071:PKCS12 routines::mac verify failure` |
| An HMAC OpenSSL does not know | `0308010C:digital envelope routines::unsupported` |
| A key derivation other than PBKDF2 | `11880106:PKCS12 routines::passed invalid argument` |
| No iteration, or a negative count | `1C80007B:... invalid iteration count`, `0780007D:... negative value unsupported` |
| A field too many in the parameters | `06800094:asn1 encoding routines::sequence length mismatch` |
| A field too many after the MAC | not the prefix above but `error reading PKCS12 file '<name>'` |
| The MAC right, the contents encrypted under another passphrase; or no MAC and a wrong passphrase | `1C800064:Provider routines::bad decrypt` |

The official Windows build (LibreSSL) refuses every PBMAC1, exit 58.

## Decision

- Where OpenSSL is matched, `Pkcs12Pbmac1` checks the MAC, and only then does the BCL get the file, written again without its MAC. The
  MACs are compared in constant time. Nothing is decrypted before the MAC is right.
- `Curl.Cryptography` gains `HmacByHashName` and `Pbkdf2`: the BCL has no HMAC with SHA-224, none with SHA-3 on macOS, and its PBKDF2 takes neither.
- The weak hashes stay accepted, as curl accepts them: MD5 and SHA-1 are not known to be broken inside an HMAC.
- LibreSSL and Schannel keep refusing the file, through the BCL.

## Consequences

- A PBMAC1 with SHA-512/224 or SHA-512/256 is refused as an unknown HMAC until BL-7307 adds those hashes.
- An iteration count above 2,147,483,647 is refused as an invalid count. curl was not measured with one.
- A file with an empty passphrase and PKCS#12's own triple DES opens in Curl and not in curl, whose OpenSSL then decrypts with no passphrase
  instead of an empty one. It is in `Documentation/Known-Upstream-Curl-Defects.md`.
