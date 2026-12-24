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
completed:
---
# BL-7319 — Write the TLS version and key group of a TLS 1.2 handshake in -v as curl does

## Goal

In the OpenSSL build, `-v` names the same TLS version for a TLS 1.2 server's ServerHello, and the same key group for a resumed TLS 1.2 session, as curl 8.24.0.

## Context

Measured on 2026-12-24 in BL-7291 on Linux: `curl -v` with two URLs of `openssl s_server -tls1_2`, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`).

- When TLS 1.3 is offered and the server takes TLS 1.2, curl writes `TLSv1.3 (IN), TLS handshake, Server hello (2):`; Curl writes `TLSv1.2 (IN), ...`. Seen in a full handshake and a resumed one.
- For the resumed connection curl writes `SSL connection using TLSv1.2 / ECDHE-RSA-AES256-GCM-SHA384 / x25519 / UNDEF`; Curl writes `[blank]` for `x25519`.
  The full handshake's line is the same in both.

Every other TLS line of that run is the same. Other curl or OpenSSL versions were not measured.

## Acceptance criteria

- [ ] Both lines are as curl 8.24.0 writes them, also with `--tls-max 1.2`, which is to be measured first.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected line (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
