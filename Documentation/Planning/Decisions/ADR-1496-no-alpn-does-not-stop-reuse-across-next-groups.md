# ADR-1496: --no-alpn does not stop reuse of a connection across --next groups

- **Status:** Accepted
- **Date:** 2026-11-28
- **Decided by:** Decided by Claude under Stewart's delegation (BL-6134)
- **Amends:** [ADR-0285](ADR-0285-next-option-groups-share-one-connection-cache-and-reuse-on-matching-settings.md)'s list of what two option groups must share

## Context

`OptionGroupConnectionSettings`, which a `--next` group's pooling connector puts in its pool
keys, held the origin's and the HTTPS proxy's TLS options with their ALPN switch, so a later
group given `--no-alpn` never reused an earlier group's connection, over cleartext too.

Measured with curl 8.22.0's Windows build (BL-6115), one kept-alive `http://` connection,
`-w "[%{num_connects} %{local_port}]" URL --next --no-alpn -w ... URL` prints `[1 P][0 P]`.
curl's `Curl_ssl_conn_config_match` compares no ALPN setting.

## Decision

`OptionGroupConnectionSettings` leaves `--no-alpn` out of what it compares, for the origin's and
the HTTPS proxy's TLS options alike: `UseAlpn` is left on in both. Which connection a group may
take by the HTTP version it speaks stays the pool's rule (ADR-1491).

## Why

It is curl's rule. `--no-alpn` changes what a new handshake offers, and a reused connection
makes no handshake.

## Consequences

Over TLS too, a `--no-alpn` group reuses a connection an earlier group opened with ALPN, one
that agreed `h2` included while the group's version options allow HTTP/2.
