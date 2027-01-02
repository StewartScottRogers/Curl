---
id: BL-7721
title: webtransport and DNS over QUIC honour the TLS version, cipher and --cert options
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport, Extended/Protocols/DnsQuery]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7721 — webtransport and DNS over QUIC honour the TLS version, cipher and --cert options

## Goal

A TLS version, cipher or client certificate option that `webtransport://` or DNS over QUIC cannot meet fails the transfer instead of being ignored.

## Context

Found while fixing BL-7714 and BL-7715 (EXT-348, EXT-349), the same fault in `coaps`. Both run their own QUIC handshake and take from `ITlsProvider` only the verdict on the server's chain, so `--tls-max 1.2`, `--tls13-ciphers` and `--cert` look ignored. Read from the code (`WebTransportQuicDialer`, `DnsQuicTransport`), not measured: reproduce first. ADR-2054 is the pattern; QUIC needs the TLS 1.3 counterpart of `TermsOfOwnTls12Handshake`. Check `Curl.Extension.EncryptedDns`' DNS over QUIC too.

## Acceptance criteria

- [x] `--tls-max 1.2` fails both before anything is sent, and a `--cert` file that does not exist is exit 58.
- [x] `--tls13-ciphers` limits the suites offered where the matched curl build honours it.
- [x] A valid `--cert` is sent when the server asks for one, or the transfer is refused.
- [x] Focused unit tests pin each.

## Notes

Commit 6590ced40a, ADR-2057. Also covers fitness findings EXT-352 (`--ciphers`, `--tls13-ciphers`, `--curves`, `--tls-max`) and EXT-353 (`--cert`), which Surly measured while this was open.

Cause: `WebTransportQuicDialer` and `DnsQuicTransport` took only the certificate verdict from the TLS provider. `ITlsProvider.TermsOfOwnQuicHandshake` now gives the suites, groups and client certificate the options leave, or the refusal, read by `QuicTlsOptions`, which `QuicDialer` shares. ADR-2054's `Tls12HandshakeTerms` is now `OwnHandshakeTerms`.

Reproduced first: all three options ended 7 against a closed port. The built curl now gives, on both schemes, 35 for `--tls-max 1.2`, 59 for `--ciphers`, `--tls13-ciphers` and `--curves NOPE`, and 58 for `--cert nosuch.pem`, the exit codes its `--http3-only` gives. A valid `--cert` is proved against the in-memory QUIC server only, which checks the signature; not against a real server.

`--dns-over-quic` was checked and left alone: like `--doh-url` it takes only the trust settings (ADR-1810). Left out: `--engine` and the issuer from `--cacert` (BL-7724). Found beside it: BL-7726.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 99314ba9 50763fc6 c14f6fdb 278e267a.
- 2027-01-01: Doing -> Done. CI run 53235487176 passed
