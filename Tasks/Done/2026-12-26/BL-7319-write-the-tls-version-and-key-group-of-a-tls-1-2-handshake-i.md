---
id: BL-7319
title: Write the TLS version and key group of a TLS 1.2 handshake in -v as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltHandshakeMessageTrace.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7319 — Write the TLS version and key group of a TLS 1.2 handshake in -v as curl does

## Goal

In the OpenSSL build, `-v` names the same TLS version for a TLS 1.2 server's ServerHello, and the same key group for a resumed TLS 1.2 session, as curl 8.24.0.

## Context

Measured on 2026-12-24 in BL-7291 on Linux: `curl -v` with two URLs of `openssl s_server -tls1_2`, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`).

- When TLS 1.3 is offered and the server takes TLS 1.2, curl writes `TLSv1.3 (IN), TLS handshake, Server hello (2):`; Curl writes `TLSv1.2 (IN), ...`. Seen in a full handshake and a resumed one.
- For the resumed connection curl writes `SSL connection using TLSv1.2 / ECDHE-RSA-AES256-GCM-SHA384 / x25519 / UNDEF`; Curl writes `[blank]` for `x25519`.
  The full handshake's line is the same in both.

Measured again in BL-7289 with `--cacert` in place of `-k`, for an origin and for an HTTPS proxy. Three more differences, all in a resumed handshake:

- curl writes the whole `Server certificate:` or `Proxy certificate:` block again, with `OpenSSL verify result: 0` and `SSL certificate verified via OpenSSL.`; Curl writes none of it.
- curl writes `SSL verify result: 0` after `SSL reusing session with ALPN '-'`; Curl does not.
- For an origin, curl writes both of those before `ALPN: curl offers ...`; Curl writes `SSL reusing session` after it.

The proxy was measured over TLS 1.2 and TLS 1.3, the origin over TLS 1.2 only. Other curl or OpenSSL versions were not measured.

## Acceptance criteria

- [x] The other lines of a resumed handshake, with an origin and with an HTTPS proxy, over TLS 1.2 and TLS 1.3, are as curl 8.24.0 writes them.
- [x] Both lines are as curl 8.24.0 writes them, also with `--tls-max 1.2`, which is to be measured first.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected line (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done as one change with BL-7303 and BL-7292 (ADR-1918); the comparison with curl and the test results are in the Notes of BL-7292.

- The server's first message is traced with the highest version offered: `TLSv1.3 (IN), ... Server hello (2)` from a TLS 1.2 or 1.1 server, and `TLSv1.2 (IN)` with `--tls-max 1.2`, measured first.
  Two older unit tests pinned the negotiated version there and were changed.
- A resumed TLS 1.2 session names the key group of its full handshake: `x25519` and `secp384r1` were compared, and `[blank]` for an RSA key exchange.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 072d764e 77af1190 9a7c6588 c271975f.
- 2026-12-24: Doing -> Done. CI run 51723002546 passed
