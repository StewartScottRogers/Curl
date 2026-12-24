# ADR-1796: Over QUIC `--capath`, an unusable `--cacert` and the trust lines match curl 8.24.0

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amended by:** ADR-1866 (the OpenSSL build also trusts `/etc/ssl/certs` beside `--cacert`), ADR-1867 (`--ca-native` with `--cacert` or `--capath`)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7138.

## Context

Measured with curl 8.24.0 and `--http3-only` on Windows (LibreSSL for QUIC) and Linux (OpenSSL 4.1.1):

| Options | Windows | Linux |
|---|---|---|
| `--capath` alone | names `CApath` only and trusts that directory alone; a public site with an empty directory is exit 60 | names the default `CAfile` and the `CApath`, and trusts both |
| `--ca-native --capath` | names and trusts the Windows stores and the directory | not measured |
| `--cacert` | names `CAfile` | names `CAfile`, and `CApath: /etc/ssl/certs`, which it also trusts |
| unusable `--cacert`, exit 77 | `error adding trust anchors from locations:  CAfile: <file> CApath: <directory or none>` | `error adding trust anchors from file: <file>` |
| unusable `--crlfile`, exit 82 | `error loading CRL file: <file>` after the trust lines | the same |

- A directory is searched by hashed name. An empty or missing one is exit 60, not 77.
- Exits 77 and 82 try every address and end in `Failed to connect to <host>:<port> after N ms: ` and curl's words for the code.
  `%{ssl_verify_result}` is 1.
- `-k` with an unusable `--cacert` connects.
- `%{ssl_verify_result}` is 1 for any refused chain, one the Windows stores judged included.
- The Windows build prints `OpenSSL verify result: <hexadecimal>` before its verdict.

## Decision

- `QuicDialer` trusts the `--capath` directory alone on the Windows build when neither `--cacert` nor `--ca-native` is given.
- An unusable `--cacert` or `--crlfile` is a failed attempt like any other: its reason is printed, and the next address is tried.
- The OpenSSL build names `/etc/ssl/certs` as its `CApath` when `--capath` is not given, over TCP too.

## Consequences

- `--capath` alone on Windows refuses over HTTP/3 what it accepted before from the Windows stores.
- The OpenSSL build of Curl prints the default `CApath` beside `--cacert` but does not trust it, so it refuses some servers curl accepts.
  A separate task covers it.
- With `--ca-native` beside `--cacert`, or `--capath` on Windows, Curl does not combine the two stores the way curl does. A separate
  task covers it.
