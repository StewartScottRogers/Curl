# ADR-1872: A `-b` file cookie for a public suffix is kept, host-only

- **Status:** Accepted
- **Date:** 2026-12-24
- **Task:** BL-7195 (fitness finding STD-621). Amends what BL-2165 and BL-6261 built.

Decided by Claude under Stewart's delegation.

## Context

Curl followed curl 8.22.0: a cookie loaded by `-b` whose domain is a public suffix (every single label, such as
`intranet`, and names such as `co.uk`) was dropped with a `-v` line, except `localhost` and a host-only line for a
label no rule names. So a jar holding `.intranet TRUE` sent nothing to `intranet`.

curl 8.24.0 (the official Windows build, libpsl 0.23.3), measured on 2026-12-24, keeps such a cookie and makes it
host-only: `.intranet`, `.test`, `.co.uk`, `uk`, `github.io`, `.localhost` and `[::1]` are written back by `-c` with
`FALSE`, and no `-v` line is written. The cookie goes to that host and to no name under it. A `Set-Cookie:` line in the
file with such a `Domain` is kept the same way. `.example.com`, `.a.intranet`, `.www.ck` and IP addresses keep `TRUE`.
A domain over 255 characters is still dropped with the `-v` line, and an empty one is dropped with none.

## Decision

Curl does what curl 8.24.0 does, on every platform (ADR-1641). A cookie received from a server is unchanged.

## Consequences

- Upstream test409 and test2582 still hold: neither sends a public suffix cookie to a subdomain.
- `curlimages/curl:8.24.0` (OpenSSL, libpsl 0.21.5) writes the same jar, measured the same day.
