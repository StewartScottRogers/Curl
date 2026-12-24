# ADR-1917: A --capath root is not used when the CA file or an earlier directory holds its name

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-0836

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7293.

## Context

Curl trusted every certificate of a `--capath` directory beside the CA file's. OpenSSL looks in a hashed directory only for a subject name
that nothing loaded before it holds, so it never sees another root of such a name.

Measured on 2026-12-24 on Linux with curl 8.24.0 (OpenSSL 4.1.1) over TCP. The server's root is named X, and "other" is another root named X.

| CA file | Directories | Exit code, verify result |
|---|---|---|
| other, or other with X in another letter case and spacing | the server's root | 60, 20 |
| the default bundle with other added | the server's root | 60, 20 |
| a root of another name, or none given | other, then the server's root | 60, 20 |
| holds the server's name | the server's own self-signed certificate | 60, 18 |
| the server's root | other | 0 |
| a root of another name | the server's root; the server's root, then other; or one directory with both | 0 |

## Decision

- In the OpenSSL build a directory's certificate is trusted only when the CA file, or the built-in bundle, and the directories before it hold
  none of its subject name. The names are compared in OpenSSL's canonical form, in which letter case and spacing do not count.
- Several certificates of one name in one file or one directory are all still trusted.
- HTTP/3 on Windows follows the same rule for `--cacert` and `--capath`: curl's Windows build gave exit 60 there too, as BL-7293 records.

## Consequences

- A server under a directory root whose name the CA file also holds is exit 60 where it was accepted.
- What curl does over HTTP/3 on Windows when `--ca-native` is given and a Windows root has a directory root's name was not measured. Curl still trusts both.
