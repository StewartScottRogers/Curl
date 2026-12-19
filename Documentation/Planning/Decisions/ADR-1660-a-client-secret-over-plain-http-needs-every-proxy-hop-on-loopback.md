# ADR-1660: A client secret over plain http through a proxy needs every hop of the proxy route on loopback

- Status: Accepted
- Date: 2026-12-18
- Decided by Claude under Stewart's delegation (EXT-216, BL-6897). Amends ADR-1621.

## Context

ADR-1563, ADR-1613 and ADR-1621 let `--oauth2-client-secret` go to a plain-`http` token or device endpoint only when the
request never leaves the machine. ADR-1621 checked only the host of the transfer's proxy (`ITransferContext.Proxy`). An
outside fitness review (EXT-216) found that `--preproxy socks5://<remote> -x http://127.0.0.1:<p>` passed that check: the
connector dials the pre-proxy first and speaks to the loopback HTTP proxy inside the SOCKS tunnel, so the remote SOCKS server
received the `POST` with `Authorization: Basic` (the client secret) in cleartext. A `--resolve` entry for the proxy's host
and port is a second such route: the connector looks the proxy up in its DNS cache, where `--resolve` entries sit, before
it treats the host as an IP literal, so `--resolve 127.0.0.1:<p>:<remote>` sends a loopback proxy off the machine.

## Decision

- `ExtensionConnectionOverrides` carries the transfer's `--preproxy` text beside its `--resolve` and `--connect-to` values;
  `Curl.Console` and `Curl.Api` fill it.
- With a client secret and a proxy selected for the transfer, a plain-`http` endpoint the no-proxy list does not exempt is
  refused with exit 2 and `--<option> needs an https URL when a client secret is sent` unless every hop stays on loopback:
  - the proxy, and the pre-proxy when one is given (with no `-x` the pre-proxy is the transfer's proxy itself; with an HTTP
    or HTTPS `-x` the connector reaches that proxy through it);
  - each hop counts as on loopback when a `--resolve` entry pins its host and port only to loopback addresses, or, with no
    such entry, when its host is a loopback IP literal. The endpoint itself already follows this rule (ADR-1613).
- A pre-proxy text that does not parse counts as leaving the machine. Such a transfer fails choosing its proxy before any
  hook runs, so the case only keeps the rule closed.

## Consequences

- The EXT-216 repro exits 2 and the SOCKS server sees no connection; `--preproxy socks5://127.0.0.1:<p>` still reaches the
  token endpoint through the loopback route.
- Every route a proxied token request can leave the machine by is now checked: a remote `-x` or proxy variable (ADR-1621), a
  remote `--preproxy`, and a `--resolve` entry for a proxy hop. `--connect-to` maps only the origin, never a proxy (upstream
  test 2050), and `--unix-socket` drops the proxy, so neither adds a route.
- `Curl.Extension.OAuth2.UnitLibrary` references `Curl.Core.UnitLibrary` to read the pre-proxy text with `ProxyUrlParser`, as
  the engine does.
