# ADR-1691: --privacy-pass reaches the issuer through the proxy each request's URL selects

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation (fitness finding EXT-234, BL-6987). Extends ADR-1662.

## Context

`--privacy-pass` asked the issuer for its directory and for tokens over curl's connector with no proxy on the target, so
`-x` and the proxy variables did not apply and the issuer saw the client's address. ADR-1662 already gives the OAuth 2.0
and OTLP requests a proxy chosen by their own URL.

## Decision

- `PrivacyPassHttpClient` takes the same `EndpointProxySelector` and no-proxy list and routes every request with
  `ProxiedEndpointRoute`, choosing by that request's URL: the directory and the token request URL may differ.
- Proxy text that cannot be used fails the transfer with the selector's exit code before any connection, and a proxy that
  does not answer fails it with the connector's; neither ever falls back to a direct connection.
- Like every `ProxiedEndpointRoute`, the issuer's certificate and host name are now checked even under `-k`, which names
  trust for the transfer's own server only, as for the OAuth 2.0 and OTLP endpoints (ADR-1596, ADR-1601). `--cacert` and
  `--capath` still apply to the issuer.

## Consequences

- An issuer with a self-signed certificate, reached before with `-k`, now needs `--cacert`.
- A forwarded `http` request carries the proxy's credential as `Basic` only, and `-p` does not turn it into a tunnel, as
  for the other extension endpoints.
