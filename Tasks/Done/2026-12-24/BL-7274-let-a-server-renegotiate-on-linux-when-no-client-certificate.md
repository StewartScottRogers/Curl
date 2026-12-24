---
id: BL-7274
title: Let a server renegotiate on Linux when no client certificate or -v picks the hand-built TLS client (STD-593)
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Security/Tls/Curl.Tls.UnitLibrary, Transfer/Engine/Curl.Engine.UnitTests, Hosts/Curl/Curl.Console.UnitTests, Documentation/Product/Product-Overview.md]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7274 — Let a server renegotiate on Linux when no client certificate or -v picks the hand-built TLS client (STD-593)

## Goal

A plain HTTPS GET on Linux succeeds against a TLS 1.2 server that renegotiates, as curl 8.24.0 does.

## Context

Measured in BL-7208 (2026-12-23, build at 46cb3acc6e) against curl 8.24.0 and a loopback stand-in. Linux container. Server: `openssl s_server -www -tls1_2 -cert leaf.pem -cert_chain int.pem -key leaf.key` (OpenSSL 3.0.13). `curl -q -sS -m 8 -k https://localhost:P/reneg` (also `/renegcert`, and `--cacert root.pem` for `-k`). curl: 200, exit 0. Curl: at once exit 56, `OpenSSL SSL_read: OpenSSL/3.5.5: error:0A0000F5:SSL routines::unexpected record, errno 0`. With `-v`, or with `--cert`, Curl gives 200. Only read: without those options Linux uses SslStream (the finding's set-up text). Not checked: a server that requires the certificate (Apache `SSLVerifyClient require`) with none given, which must still end promptly with 56.

## Acceptance criteria

- [x] The built curl on Linux gives 200 for both paths without -v and without --cert, with -k and with --cacert.
- [x] A unit test pins which TLS client a plain Linux transfer uses, or how it answers a HelloRequest.

## Notes

- Cause: the server sends its response straight after the HelloRequest. `SslStream` answers with `SSL_do_handshake`, which refuses data there; curl's
  `SSL_read` accepts it. A bare `SslStream` program fails the same way under every setting tried. Every OpenSSL-build connection now runs on the
  hand-built client (ADR-1878); the unit test is `ChooseInBuild_WithAPlainOptionSetInTheOpenSslBuild_IsTheHandBuiltClient`.
- Measured 2026-12-23 and 24, Linux containers, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`) against the built Curl: `/reneg` and `/renegcert` of
  `openssl s_server` 3.5.9 give 200 plain, with `-v` and with `--cert`, each with `-k`, and plain with `--cacert`.
- The case left open: Apache 2.4.71 with `SSLVerifyClient require` on one path and no `--cert` ends at once with exit 56 and the server's
  handshake_failure alert, as curl; `optional` gives 200, a 3 MB POST included.
- 61 transfers against 21 TLS server set-ups, and 19 against nginx over HTTP/1.1 and HTTP/2, give curl's results; ADR-1878 has the table.
- Two differences found on the way and corrected: `%{ssl_verify_result}` when the server ends the handshake, and the reset that could hide
  the server's alert, because a TLS 1.2 flight went out message by message.
- Insecure renegotiation is refused as before (ADR-0154); every server at hand supports `renegotiation_info`, so this rests on the unit tests.
- macOS takes the same route and was not measured.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 24ee8c34 063ebb55.
- 2026-12-24: Doing -> Done. CI run 51552329735 passed
