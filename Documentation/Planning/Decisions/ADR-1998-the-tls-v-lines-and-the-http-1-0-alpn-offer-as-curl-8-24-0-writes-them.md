# ADR-1998: The TLS `-v` lines and the `--http1.0` ALPN offer as curl 8.24.0 writes them

- Status: Accepted
- Date: 2026-12-27
- Tasks: BL-7041 (STD-495, STD-549, STD-550)
- Decided by Claude under Stewart's delegation.
- Amends ADR-0141 (what `--http1.0` offers).

## Context

Measured against loopback servers with curl 8.24.0 on OpenSSL (`curlimages/curl:8.24.0`, `i81b4u/byo-curl:8.24.0-2026121601`), a
Schannel build of 8.24.0 (Git for Windows) and Windows' own curl 8.23.0 (Schannel).

## Decision

- `--http1.0` offers `http/1.0,http/1.1` through ALPN on every platform.
- The Schannel build's certificate block covers the server's own certificate only, and gives a key's size as
  `RSA Public Key (2048 bits)` or `ECC Public Key (256 bits)`. `%{certs}` keeps `RSA Public Key:2048`.
- The Schannel build warns of `--ciphers` for any list, a refused one included, when TLS 1.3 would be offered beside an earlier
  version: not with `--tlsv1.3`, nor with `--tls-max 1.2`.
- The OpenSSL build names an Ed25519 key `ED25519 (256/128 Bits/secBits)`.
- A chain refused in TLS 1.2 is refused before the message after `Certificate` is traced.
- The trust anchors an origin shares with its HTTPS proxy are named once (`SharedTrustAnchorNotingTransferEvents`): same file
  and directory, both verified, no blob and no revocation lists. Otherwise they are named for each.
- LDAP StartTLS reports the connect again once the session is on TLS, and a handshake's failure once.

## Consequences

Curl's offer of `h2,http/1.1` in the Schannel build is unchanged (ADR-1274).
