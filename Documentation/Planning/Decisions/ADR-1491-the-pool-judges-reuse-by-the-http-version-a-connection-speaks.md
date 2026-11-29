# ADR-1491: The pool judges reuse by the HTTP version a connection speaks, not by the version option

- **Status:** Accepted
- **Date:** 2026-11-28
- **Decided by:** Decided by Claude under Stewart's delegation (BL-6115)
- **Amends:** [ADR-0285](ADR-0285-next-option-groups-share-one-connection-cache-and-reuse-on-matching-settings.md)'s list of what two option groups must share

## Context

`OptionGroupConnectionSettings`, which a `--next` group's pooling connector puts in its pool
keys, held the ALPN list the group's HTTP version offers over TLS. `--http1.0` and `--http1.1`
offer `http/1.1` and no version option offers `h2,http/1.1`, so a later group with another of
these never reused the earlier group's connection, over cleartext too (fitness finding STD-242).

Measured with curl 8.22.0's Windows build (`Record-CurlExchange.ps1`, one kept-alive
`http://` connection, `-w '%{num_connects} %{local_port}'`): none then `--http1.1`, none then
`--http1.0`, `--http1.0` then none and `--http1.1` then none each print `[1 P][0 P]`. That build
has no HTTP/2, so the HTTP/2 cases follow curl 8.22.0's `url_match_conn` (`lib/url.c`): the
version the connection speaks must be one the asking transfer allows; the ALPN list is no part
of `Curl_ssl_conn_config_match`.

## Decision

- The ALPN list leaves `OptionGroupConnectionSettings`.
- `PoolingConnector.ReusableHttpVersions` says which versions a connector's `http` and `https`
  transfers may take: HTTP/1.x alone under `--http1.0` and `--http1.1`, HTTP/2 alone under
  `--http2-prior-knowledge`, either otherwise. It applies to idle and shared connections.
- A connection speaks HTTP/2 when it agreed `h2` with ALPN, was opened by a connector allowing
  HTTP/2 alone (prior knowledge has nothing to negotiate), or holds a multiplexing session (an
  h2c upgrade). Otherwise it speaks HTTP/1.x.
- QUIC connections keep their own keys and are not judged by it.

## Why

It is curl's rule, and it keeps what the old comparison protected: an `--http1.1` group never
takes an HTTP/2 connection, and `--http2-prior-knowledge` never takes an HTTP/1.x one. A rule in
the pool key cannot say this, because the version is known only once a connection is open.

## Consequences

A group with no version option now reuses a `--http2-prior-knowledge` group's connection, as
curl does. Under `-Z`, an HTTP/1.x connection one group opened marks its key as not
multiplexing for every group with the same settings.

## Addendum, 2026-11-29: prior knowledge says HTTP/2 only of a cleartext connection to the origin (BL-6147)

Decided by Claude under Stewart's delegation. It narrows the third Decision bullet.

A connector allowing HTTP/2 alone opens a connection speaking HTTP/2 only over cleartext straight
to the origin: no TLS, no forward or tunnelling proxy and no ALPN protocol. Any other connection it
opens speaks HTTP/2 when it agreed `h2` with ALPN or holds a multiplexing session, so one that
holds neither is HTTP/1.x, and a `--http1.0` or `--http1.1` group takes it. Reading the connector's
option alone labelled a forward-proxy connection and an `https` connection without ALPN as HTTP/2.

Measured with curl 8.18.0's nghttp2 build (`Record-CurlExchange.ps1`, a loopback proxy,
`-x http://127.0.0.1:P http://a/`, `-w '%{num_connects} %{conn_id}'`; the platform's 8.22.0 build
has no HTTP/2). The first transfer, under `--http2-prior-knowledge`, prints `[1 0]` and `-v` says
`Ignoring HTTP/2 prior knowledge due to proxy`. After it, `--next --http1.1` and `--next` with no
version option print `[0 0]` (reused); `--next --http2-prior-knowledge`, or a second URL in the
same group, prints `[1 1]` (a new connection).

`Curl.Original.Protocol.Http` speaks HTTP/1.x to a forwarding proxy, HTTP or HTTPS, under prior
knowledge, writing `Ignoring HTTP/2 prior knowledge due to proxy` before `using HTTP/1.x` on each
connection it opens, and leaves no HTTP/2 session there (BL-6152). Through a tunnel, straight to an
`http://` origin, and over TLS that agreed no ALPN protocol, it speaks HTTP/2 from the first byte,
as the same curl does (measured, BL-6152).
