# ADR-2015 — An `h2` proxy gets CONNECT-UDP as an extended CONNECT

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7049. Amends ADR-0250.

## Context

ADR-0250 point 6 sent the HTTP/1.1 upgrade request to every proxy "until measured otherwise" (STD-567). curl 8.24.0
under `--proxy-http2`, against a proxy that agrees `h2`, sends an extended CONNECT: `:method CONNECT`, `:scheme https`,
the proxy as `:authority`, `:path /.well-known/masque/udp/<host>/<port>/`, `:protocol connect-udp` and
`capsule-protocol: ?1`, with no `user-agent`. It sends it although the proxy's SETTINGS offer no
`ENABLE_CONNECT_PROTOCOL`, takes any `2xx` with or without `capsule-protocol`, and carries the capsules in the
stream's DATA. Measured against `Record-CurlExchange.ps1 -Http2` with the official Windows build.

## Decision

- The CONNECT-UDP proxy handshake offers `h2,http/1.1` under `--proxy-http2`, and an `h2` proxy gets curl's request,
  `-v` lines and `Failed to establish CONNECT-UDP tunnel, response <n>` (exit 7). Nothing goes to `-D`.
- A `407` is not answered, and `--proxy-header` values are not sent on the `h2` request, as none was measured.
- An exchange the proxy resets or breaks is exit 56, as for the `h2` CONNECT tunnel (ADR-1686).
