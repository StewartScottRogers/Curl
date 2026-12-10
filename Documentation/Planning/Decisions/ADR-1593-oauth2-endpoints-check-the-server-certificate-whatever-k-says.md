# ADR-1593: OAuth2 endpoints check the server certificate whatever -k says

- Status: Accepted
- Date: 2026-12-10
- Decision: Decided by Claude under Stewart's delegation (BL-6660, fitness finding EXT-189)

## Context

The OAuth2 extension asks its token and device authorization endpoints through the option group's
connector (ADR-1030, ADR-1039), which carries the transfer's TLS options, `-k` included. The outside
fitness review of 2026-12-10 (EXT-189) showed `-k` given for the transfer also turning off the
certificate checks on those endpoints, so `--oauth2-client-secret` went by HTTP Basic to a server
whose certificate did not verify. ADR-1563 requires TLS wherever the client secret goes (RFC 6749
§2.3.1, §3.2), and TLS without a certificate check does not protect it from an active attacker. curl
itself keeps `-k` to the transfer's own server and has separate switches for its other endpoints
(`--proxy-insecure`, `--doh-insecure`).

## Decision

- `ConnectTarget` gains `IgnoresInsecure`: the handshake checks the server certificate and host name
  even when `-k` is given. `--cacert`, `--capath`, a CA blob and `--pinnedpubkey` still apply, so a
  private CA keeps working.
- `TcpConnector.TrustedAs` honours it through `IInsecureIgnoringTlsProvider`, which both of Curl's TLS
  providers (`SslStreamTlsProvider`, `HandBuiltTlsProvider`) implement by copying themselves with
  `Insecure` and `ChecksHostNameWhenInsecure` off. A provider that cannot (a test fake, or a wrapper an
  extension supplies) runs as it is.
- `OAuth2HttpClient` sets it on every endpoint connect: the token endpoint (and the token cache's
  refresh there) and the device authorization endpoint. It is set whether or not a client secret is
  given, since the access token the endpoint returns is sent to the transfer's server and must come
  from the endpoint the user named.
- A failed check fails the transfer with the connector's exit code, 60, before any request is
  written; the transfer is never made.
- No option to skip the check is added now; one would be its own `--oauth2-*` option, never `-k`.

## Consequences

`-k` no longer weakens the OAuth2 endpoints. A user whose token endpoint has a self-signed or
private-CA certificate gives `--cacert` (or `--capath`) for it; that CA is then trusted for the
transfer's server too, as curl's `--cacert` always is.
