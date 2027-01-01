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
completed:
---
# BL-7721 — webtransport and DNS over QUIC honour the TLS version, cipher and --cert options

## Goal

A TLS version, cipher or client certificate option that `webtransport://` or DNS over QUIC cannot meet fails the transfer instead of being ignored.

## Context

Found while fixing BL-7714 and BL-7715 (EXT-348, EXT-349), the same fault in `coaps`. Both run their own QUIC handshake and take from `ITlsProvider` only the verdict on the server's chain, so `--tls-max 1.2`, `--tls13-ciphers` and `--cert` look ignored. Read from the code (`WebTransportQuicDialer`, `DnsQuicTransport`), not measured: reproduce first. ADR-2054 is the pattern; QUIC needs the TLS 1.3 counterpart of `TermsOfOwnTls12Handshake`. Check `Curl.Extension.EncryptedDns`' DNS over QUIC too.

## Acceptance criteria

- [ ] `--tls-max 1.2` fails both before anything is sent, and a `--cert` file that does not exist is exit 58.
- [ ] `--tls13-ciphers` limits the suites offered where the matched curl build honours it.
- [ ] A valid `--cert` is sent when the server asks for one, or the transfer is refused.
- [ ] Focused unit tests pin each.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 99314ba9 50763fc6 c14f6fdb 278e267a.
