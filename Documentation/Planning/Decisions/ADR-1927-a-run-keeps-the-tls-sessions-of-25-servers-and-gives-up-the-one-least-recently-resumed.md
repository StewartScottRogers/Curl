# ADR-1927: a run keeps the TLS sessions of 25 servers and gives up the one least recently resumed

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7326)
- Amends: [ADR-1877](ADR-1877-a-tls-session-is-offered-again-in-its-run-only-to-the-same-server-by-the-same-route.md) (how many servers' sessions a run keeps)

## Context

The run's `TlsSessionCache` kept sessions for every server visited, and `HandBuiltTlsProvider` the finished stream of the last handshake with
each. A long-lived program on `Curl.Api`, `Libcurl` or `Curl.Mcp` therefore grew with each server.

Measured on 2026-12-24 on Linux with curl 8.24.0 (OpenSSL 4.1.1): one command over 27 `openssl s_server -www` ports on the same computer, whose
page says whether the handshake was `New` or `Reused`. TLS 1.2 and TLS 1.3 gave the same answers.

| Servers in order | Last one |
|---|---|
| 1 to 25, then 1 | `Reused` |
| 1 to 26, then 1 | `New` |
| 1 to 26, then 2 | `Reused` |
| 1 to 25, 1, 26, then 1 | `Reused` |
| 1 to 25, 1, 26, then 2 | `New` |
| 1 to 27, then 26 | `New` |
| 1 to 27, then 27 or 2 | `Reused` |
| 1 to 25 twice, 26, then 1 | `New` |
| 1 to 25 twice, 26, 27, then 26 | `New` |
| 1 to 25 twice, 26 (and 27), then 2 | `Reused` |

This is what curl's source does (`lib/vtls/vtls_scache.c`). The table has 25 places. Only taking a session out to offer it marks a server as
used; storing one does not. A new server takes the place of the first without a session, or else of the one used longest ago, and among those never
used the first. So servers 26 and 27, neither resumed yet, take the same place in turn. The cache of a libcurl share is created with the same size.

## Decision

- `TlsSessionCache.MaximumPeers` is 25, and a new peer is placed by curl's rule. It holds for the caches of a share and of `--ssl-sessions` too.
- `TlsSessionSources` keeps finished handshakes for FTP data connections. Past 25 it drops the oldest whose connection has closed, never one whose
  connection is open: a control connection's data connections resume its session however many servers a parallel run visits meanwhile.

## Consequences

- A `--ssl-sessions` file with more than 25 servers is not kept whole: each one read past the 25th takes the place of the one before it.
- The limit of a share and of the `--ssl-sessions` file was read in the source, not measured: the curl measured has no `--ssl-sessions`.
- Handshakes that `SslStream` runs use the system's own cache, which this does not limit.
