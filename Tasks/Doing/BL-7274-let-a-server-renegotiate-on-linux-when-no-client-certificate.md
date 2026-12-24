---
id: BL-7274
title: Let a server renegotiate on Linux when no client certificate or -v picks the hand-built TLS client (STD-593)
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-23
completed:
---
# BL-7274 — Let a server renegotiate on Linux when no client certificate or -v picks the hand-built TLS client (STD-593)

## Goal

A plain HTTPS GET on Linux succeeds against a TLS 1.2 server that renegotiates, as curl 8.24.0 does.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. Linux container. Server: `openssl s_server -www -tls1_2 -cert leaf.pem -cert_chain int.pem -key leaf.key` (OpenSSL 3.0.13). `curl -q -sS -m 8 -k https://localhost:P/reneg` (also `/renegcert`, and `--cacert root.pem` for `-k`). curl: 200, exit 0. Curl: at once exit 56, `OpenSSL SSL_read: OpenSSL/3.5.5: error:0A0000F5:SSL routines::unexpected record, errno 0`. With `-v`, or with `--cert`, Curl gives 200. Only read: without those options Linux uses SslStream (the finding's set-up text). Not checked: a server that requires the certificate (Apache `SSLVerifyClient require`) with none given, which must still end promptly with 56.

## Acceptance criteria

- [ ] The built curl on Linux gives 200 for both paths without -v and without --cert, with -k and with --cacert.
- [ ] A unit test pins which TLS client a plain Linux transfer uses, or how it answers a HelloRequest.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 24ee8c34 063ebb55.
