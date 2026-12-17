# ADR-1648 — A proxy without a port defaults to 1080 for http and no scheme, as curl 8.24.0

- Status: Accepted
- Date: 2026-12-16
- Task: BL-6800
- Amends: ADR-0024
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 (`peer: use the given proxy port, fall back to the documented default`, `lib/peer.c`) takes the
documented default when proxy text names no port: `CURL_DEFAULT_PROXY_PORT`, 1080, for every proxy but an
https one, which gets `CURL_DEFAULT_HTTPS_PROXY_PORT`, 443. Measured against curl 8.24.0 on 2026-12-16:
`-x http://127.0.0.1 http://example.invalid/` fails with `Failed to connect to 127.0.0.1:1080 over proxy
127.0.0.1`, as do `-x 127.0.0.1`, `-x http://127.0.0.1:` and `-x http://[::1]` (`::1:1080`). ADR-0024 had
recorded port 80 for `http` and for text with no scheme, the default of curl 8.21.0.

## Decision

- `ProxyUrlParser` gives the `http` scheme, text with no scheme (`ProxyKind.Http` and `ProxyKind.Http10`) and
  every SOCKS kind port 1080 when the text names none, an empty port after `host:` with a scheme included.
- `https` stays 443; an explicit port, `:0` included, is kept as written; `CURLOPT_PROXYPORT` still wins over
  the default.
- ADR-0024's "`http` (and none) on 80" is superseded by this ADR for that sentence only.

## Consequences

A proxy given as `host` or `http://host` is dialled on 1080, so a script that relied on port 80 now fails
as it does with curl 8.24.0. Tests in `Curl.Core.UnitTests` and `Curl.Engine.UnitTests` pin the new default.
