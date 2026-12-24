# ADR-1866: the OpenSSL build trusts /etc/ssl/certs beside a CA file, as curl 8.24.0 does

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1796

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7145.

## Context

ADR-1796 named `CApath: /etc/ssl/certs` beside `--cacert`, as curl does, but did not trust it, so Curl refused servers curl accepts.

Measured on 2026-12-23 on Linux with curl.se's static curl 8.24.0 (OpenSSL 4.1.1), over TCP and HTTP/3, against three servers: one whose root is in
`/etc/ssl/certs` under its hashed name, one whose root is only in the bundle file there, and one whose root the CA file holds.

| Options | Hashed root | Bundle root | CA file's root |
|---|---|---|---|
| `--cacert` | 0 | 60 | 0 |
| `CURL_CA_BUNDLE` | 0 | 60 | 0 |
| `--proxy-cacert`, for an HTTPS proxy | 0 | 60 | 0 |
| `--cacert --capath <empty directory>` | 60 | 60 | 0 |
| `--cacert --capath /etc/ssl/certs` | 0 | 60 | 0 |
| `--cacert`, `SSL_CERT_DIR` set to another directory | 0 | 60 | 0 |
| unusable `--cacert` | 77 | 77 | 77 |

With `--cacert --crlfile`, curl also uses the directory's `<hash>.r0` lists. Debian's 8.24.0-rc2 answers the same over TCP. The `curlimages/curl`,
`byo-curl` and Fedora 8.21 builds do not trust the directory; why was not looked into. curl's Windows build has no default directory.

## Decision

- The OpenSSL build reads `/etc/ssl/certs` as it reads a `--capath`, certificates and revocation lists by hashed name, when a CA file is used
  (`--cacert`, `CURL_CA_BUNDLE`, `--proxy-cacert`) and `--capath` is not given. `--capath`, an empty one too, replaces it.
- This follows curl.se's own build, which ADR-1796's trust lines already follow, rather than the builds that do not trust it.
- The Windows build has none, over TCP or QUIC, though its QUIC certificates are judged as the OpenSSL build's.
- A `CURLOPT_CAINFO_BLOB` is trusted alone, as before: it was not measured.

## Consequences

- On Linux `--cacert` no longer limits trust to that file. `--cacert <file> --capath <empty directory>` does, as with curl.
- Curl's own Linux build was compared with this table over TCP and HTTP/3 (not the proxy row) and gives the same exit codes, those with `--crlfile` too.
- `--capath` without a CA file still trusts the system store's directory beside it, where curl trusts only the bundle file and the directory given (BL-7263).
