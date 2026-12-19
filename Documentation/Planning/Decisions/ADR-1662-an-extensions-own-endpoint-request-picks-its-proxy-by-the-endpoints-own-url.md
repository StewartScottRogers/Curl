# ADR-1662: An extension's own endpoint request picks its proxy by the endpoint's own URL

- Status: Accepted
- Date: 2026-12-18
- Decided by Claude under Stewart's delegation (EXT-220, BL-6900). Amends ADR-1621.

## Context

ADR-1621 sent the OAuth 2.0 token and device requests and the `--otel-endpoint` export through "the proxy selected for the
transfer's own URL" (`ITransferContext.Proxy`). That is right for `-x` and `ALL_PROXY`, which apply to every URL, but not for
a scheme variable: an outside fitness review (EXT-220) found that `HTTPS_PROXY` with an `http` main URL left an `https`
token request direct, that `http_proxy` with an `https` main URL left an `http` export direct (so behind a proxy-only
network the span was lost with exit 0), and that `http_proxy` with an `http` main URL tunnelled an `https` token request
through `http_proxy`. curl itself picks a proxy for each URL it fetches by that URL's scheme, and so does Curl's own
sub-request (the DoH requests read the variables for the DoH URL, ADR-0904). ADR-1660's refusal of a client secret over
plain `http` checked the transfer's proxy too, so it did not see the proxy the request really went through.

## Decision

- `Curl.Extension.Abstractions` gets `Connection/EndpointProxySelector`, a choice of proxy for one endpoint URL, and
  `TransferHookServices.EndpointProxySelector`, which the host fills; `EndpointProxySelectorFor(context)` gives it, or,
  where a host gives none, the transfer's proxy for every endpoint (ADR-1621's rule, kept for test hosts).
- The hosts choose by the same rules as for a URL the transfer fetches (`TransferProxySelection`): `-x` or a SOCKS option
  (with `--preproxy`, `--proxy1.0` and `-U`) when given, else `<scheme>_proxy` of the endpoint's own scheme (`http_proxy`
  for `http`, `https_proxy` then `HTTPS_PROXY` for `https`), then `all_proxy` and `ALL_PROXY`; `--noproxy`, else
  `no_proxy`/`NO_PROXY`, is matched against the endpoint's host. `Curl.Console` builds it from the option group with the
  run's `ProxySelector`; `Curl.Api` from the handle's `EasyOptions` with the engine's (`EngineExtensionTransfer.TrySelectEndpointProxy`,
  whose `-U` user is not percent-decoded, as a library handle's is not). Extensions still read no variable themselves
  (ADR-1297).
- `OAuth2HttpClient` and `OtlpHttpExporter` take the selector and route each request by the proxy it gives
  (`ProxiedEndpointRoute`, unchanged). Proxy text that cannot be used for an endpoint fails that request before any
  connection: the token flow fails with the selector's exit code and message; the export fails as any failed export does,
  a warning that leaves the transfer's result alone.
- ADR-1660's refusal asks the same selector for each plain-`http` token or device endpoint, so it refuses a client secret
  exactly when the proxy that request would really use leaves the machine, and allows it when that endpoint's scheme
  selects no proxy even though the transfer's URL did.

## Consequences

- `HTTPS_PROXY=http://127.0.0.1:PX curl --oauth2-client-credentials https://127.0.0.1:PT/token ... http://127.0.0.1:P/echo`
  sends the proxy `CONNECT 127.0.0.1:PT`; `http_proxy=http://127.0.0.1:PX curl --otel-endpoint http://otel.example:PO/v1/traces https://...`
  sends it `POST http://otel.example:PO/v1/traces` (measured 2026-12-18 on Windows with a logging proxy, BL-6900 Notes).
- `http_proxy` alone no longer carries an `https` token request; a secret to a loopback `http` token endpoint is refused
  under a remote `http_proxy` even when the transfer's URL is `https`.
- The scheme hooks' services are unchanged: no extended protocol uses this yet.
