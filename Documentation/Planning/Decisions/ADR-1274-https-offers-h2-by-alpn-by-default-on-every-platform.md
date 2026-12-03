# ADR-1274: https offers h2 by ALPN by default on every platform

Decided by Claude under Stewart's delegation (BL-5288).

## Context

ADR-0141 measured the Schannel reference build offering `http/1.1` alone with no HTTP version option, and so Curl did the same on Windows. Surl's Phase 7 measurement (Http2.md, finding 1) shows upstream curl 8.21.0 with OpenSSL offers `h2,http/1.1` by default and speaks HTTP/2 when the server accepts. The curl manual says of `--http2`: "For HTTPS, this means curl negotiates HTTP/2 in the TLS handshake. curl does this by default." Upstream is the oracle.

## Decision

With no HTTP version option, `https` offers `h2,http/1.1` on every platform, Windows included. `--http1.1` and `-0` still offer `http/1.1` alone. The Windows `-V` Features line lists `HTTP2`, as the line already must for a build that serves it (ADR-0786).

## Consequences

ADR-0141's Windows default is amended; its other measurements stand.

The Git for Windows (Schannel) reference build lists no `HTTP2`, so the gap analysis office measured `features:HTTP2` on Windows as a gap (GF-0031, BL-6253). Curl keeps listing it, because the Features line says what the build serves and this build serves HTTP/2 by default. `Gap/Baselines/platform-exclusions.json` excludes that item on Windows with reason `decided:ADR-1274`, as it already excludes `features:HTTP3` under ADR-1282. Decided by Claude under Stewart's delegation, 2026-12-03.
