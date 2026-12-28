# ADR-1938: -v writes no `using HTTP/2` or `using HTTP/3` line

Status: Accepted. Decided by Claude under Stewart's delegation (BL-7335). Amends ADR-1668, which kept these two lines, and the `using HTTP/2` line of ADR-0141 and the `using HTTP/3` line of ADR-0144.

## Context

Measured with the official curl 8.24.0 for Windows against loopback servers: `--http2-prior-knowledge`, `--http2` over TLS with `h2` agreed by ALPN, and `--http3-only` write no `using HTTP/` line. The `[HTTP/n] [id] OPENED stream` line follows `Established connection` directly. In curl's `lib/http.c` these texts are filter trace lines (`CURL_TRC_CF`), not `infof` lines. With `--trace-config multi` curl writes its `[MULTI] [DO]` lines before the `OPENED` line.

## Decision

The HTTP library writes no `using HTTP/` line. `--trace-config multi` ties its connect groups to the first stream's `OPENED` line, or to the request over HTTP/1. The DoH resolver's own `using HTTP/2` line went the same way, measured on Windows and Linux (BL-7365).
