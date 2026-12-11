# ADR-1619: An extension's own endpoint requests go through the transfer's proxy; a client secret never crosses a remote proxy in cleartext

- Status: Accepted
- Date: 2026-12-10
- Decided by Claude under Stewart's delegation (EXT-202, BL-6700).

## Context

An outside fitness review (EXT-202) found that the OAuth 2.0 token and device authorization requests (`--oauth2-*`) and the
`--otel-endpoint` export connected straight to their endpoints while the transfer itself went through `-x`, `HTTPS_PROXY` or
`ALL_PROXY`. ADR-1134 says the export goes "through the proxy curl's options give", and ADR-1546 that no extended feature connects
directly when a proxy is selected. Behind a proxy-only network the token fetch failed and the export was lost; elsewhere the client
secret and the telemetry bypassed the proxy the user chose. Both built their `ConnectTarget` with no `Proxy`.

## Decision

- `Curl.Extension.Abstractions` gets `Connection/ProxiedEndpointRoute`, one rule for every extension that sends requests of its own
  to an `http` or `https` endpoint, given the transfer's `ITransferContext.Proxy` and `NoProxy`:
  - no proxy, or a no-proxy list that exempts the endpoint's host (`NoProxyList`, curl's `Curl_check_noproxy` rule as ADR-1290
    reads it): connect directly;
  - an `http` endpoint through an HTTP, HTTP/1.0 or HTTPS proxy: connect to the proxy as a forward proxy and send the request in
    absolute form (`POST http://host:port/path`), with `Proxy-Authorization: Basic` when the proxy carries a credential, as curl's
    DoH sub-transfers do (ADR-0904);
  - otherwise (an `https` endpoint, or any endpoint through a SOCKS proxy): tunnel to the endpoint through the proxy.
  The endpoint's certificate is still checked whatever `-k` says (ADR-1596, ADR-1601).
- The proxy used is the one selected for the transfer's own URL. `-x` and `ALL_PROXY` therefore always apply; a scheme variable such
  as `HTTPS_PROXY` applies when it is the one the transfer's URL selected. Extensions read no environment variable themselves
  (ADR-1297's rule that one selector serves every extension).
- With `--oauth2-client-secret`, a plain-`http` token or device endpoint (allowed only at a loopback address, ADR-1563, ADR-1613)
  that would go through a proxy whose host is not a loopback address is refused before any request, with exit 2 and the same
  `--<option> needs an https URL when a client secret is sent` message: through a forward proxy the secret would leave the machine
  in cleartext. An `https` endpoint through any proxy is tunnelled and stays allowed.

## Consequences

- `curl -x http://127.0.0.1:27012 --otel-endpoint http://otel.example:27096/v1/traces ...` sends the proxy
  `POST http://otel.example:27096/v1/traces`; `--oauth2-client-credentials https://tok.example/token` through it sends
  `CONNECT tok.example:443`; `--noproxy '*'` restores the direct connections.
- `NoProxyList` repeats the matcher the `oci://` handler keeps for its hops (`HopNoProxyMatcher`, ADR-1290); an extended protocol
  may move to the shared one when it next changes.
