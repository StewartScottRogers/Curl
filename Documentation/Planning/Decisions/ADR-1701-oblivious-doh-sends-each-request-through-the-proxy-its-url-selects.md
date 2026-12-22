# ADR-1701: Oblivious DoH sends each request through the proxy its URL selects

- Status: Accepted
- Date: 2026-12-22
- Decided by Claude under Stewart's delegation (fitness finding EXT-237, BL-6991). Extends ADR-1127 and ADR-1691.

## Context

`--odoh-proxy` and `--odoh-target` replace the resolver through a resolver hook (ADR-1012), which opened its connections
with a connector of its own that knew no proxy. So `-x`, the proxy variables and `--preproxy` did not apply, and the
target, which RFC 9230 keeps from learning the client's address, saw a direct `GET /.well-known/odohconfigs`.

## Decision

- **The host lends a resolver hook its services.** `IResolverHook.ResolverOver(curlResolver, ResolverHookServices)` carries
  the group's certificate checks (ADR-1695) and an `EndpointProxySelector`. The console and `Curl.Api` give the selector
  they already use for the OAuth 2.0, OTLP and Privacy Pass requests, so `-x`, `-U`, `--noproxy` and the proxy variables
  mean the same everywhere.
- **Each request chooses by its own URL**, not the transfer's: the configs GET by the target's, the query POST by the ODoH
  proxy's. An `http` request goes forwarded through an HTTP proxy, an `https` one through a tunnel, either through SOCKS.
- **It fails closed.** A proxy text that cannot be used fails the request before any connection, and a proxy that does not
  answer fails it with no other attempt. The name stays unresolved and the transfer ends with exit 6.
- **The proxy is reached as the transfer reaches it**: through `--preproxy`, an HTTPS proxy verified with
  `--proxy-cacert`, `--proxy-capath`, `--proxy-insecure`, `--proxy-pinnedpubkey` and `--proxy-cert`.
- **`-k` still holds for these connections**, unlike ADR-1691's, because they do what `--doh-url` does (BL-6389).
- The proxy's own name is resolved with curl's resolver, never through ODoH, which would need the proxy first.

## Consequences

- A user who gave `-x` for the transfer now sends the ODoH requests there too; `--noproxy` with the ODoH hosts keeps them direct.
- A proxy credential is sent as `Basic` only. `--proxy-digest`, `--proxy-ntlm`, `--proxy-anyauth`, `--proxy-header` and the
  `--socks5-gssapi` settings do not reach these requests; a proxy that insists on one refuses, and the lookup fails.
- An HTTPS proxy whose certificate is refused is reported as the ODoH proxy's or target's certificate, whichever was asked for.
- `--dns-over-tls` and `--dns-over-quic` follow the same rule since ADR-1716.
