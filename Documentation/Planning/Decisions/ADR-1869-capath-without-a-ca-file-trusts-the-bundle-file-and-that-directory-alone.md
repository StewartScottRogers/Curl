# ADR-1869: --capath without a CA file trusts the bundle file and that directory alone in the OpenSSL build

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1168, ADR-1323, ADR-1342

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7263.

## Context

With `--capath` alone Curl trusted the directory beside .NET's system store, which reads all of `/etc/ssl/certs`, so it accepted servers curl refuses.

Measured on 2026-12-23 on Linux with curl.se's static curl 8.24.0 (OpenSSL 4.1.1), over TCP and HTTP/3 with the same results, against three servers: one
whose root is in `/etc/ssl/certs` under its hashed name, one whose root is only in the bundle file `/etc/ssl/certs/ca-certificates.crt`, and one whose root is
in the directory C.

| Options | Hashed root | Bundle root | C's root |
|---|---|---|---|
| `--capath C`, with `--ca-native` too | 60 | 0 | 0 |
| `--capath <empty or missing directory>` | 60 | 0 | 60 |
| `--capath /etc/ssl/certs` | 0 | 0 | 60 |
| `--capath C:/etc/ssl/certs` | 0 | 0 | 0 |
| `SSL_CERT_DIR=C` | 60 | 0 | 0 |
| `SSL_CERT_FILE=<C's root>` | 0 | 60 | 0 |
| `SSL_CERT_DIR=<empty directory>`, `SSL_CERT_FILE=<C's root>` | 60 | 60 | 0 |
| `--capath <empty directory>` with `CURL_CA_BUNDLE`, `SSL_CERT_FILE` or `SSL_CERT_DIR` naming C's root | 60 | 0 | 60 |
| `--proxy-capath C`, for an HTTPS proxy | 60 | 0 | 0 |
| `--capath C --crlfile <C's list>` | 60 | 60 | 0 |
| `--capath C`, the bundle file unusable or gone | 77 | 77 | 77 |

Debian's 8.24.0-rc2 (OpenSSL 3.6.5) gives the same table; the last row was measured with the static build only. With `--capath C` and no `--proxy-capath`, an HTTPS
proxy under the bundle root is 60 with the static build and 0 with Debian's.

## Decision

- In the OpenSSL build `--capath` without a CA file trusts the first of `configure`'s bundle files that exists (ADR-1168) and the directory given, and never the
  system store. The environment does not name the bundle then.
- It holds for a proxy too, whose directory is `--proxy-capath`, or else `--capath`; there Curl trusts the bundle as Debian's curl does.
- A bundle file that cannot be used is exit 77. Where none of the candidates exists, the directory is all that is trusted, as in a curl whose `configure` found none.
- The Windows builds do not change: the Schannel build ignores `--capath`, and over QUIC the directory is trusted alone (ADR-1796) or beside the Windows
  stores (ADR-1867).

## Consequences

- A root only `/etc/ssl/certs` holds by hashed name is exit 60 with `--capath` where it was accepted.
- The two curls differ without any option: the static build trusts the hashed directory alone, Debian's the bundle too. Curl trusts both, as before.
