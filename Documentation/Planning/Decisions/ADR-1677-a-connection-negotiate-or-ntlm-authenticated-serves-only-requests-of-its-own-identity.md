# ADR-1677: A connection Negotiate or NTLM authenticated serves only requests of its own identity

- Status: Accepted
- Date: 2026-12-21
- Task: BL-6976
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-21 (STD-520) found that after `curl --negotiate -u : U`, a second request for `U`
with no credentials, with `-u a:b` or with `--negotiate -u x:` reused the first one's connection. Against an Apache
that binds the authentication to the connection (`GssapiConnectionBound On`) the request without credentials was
answered `200`: it ran as another identity. Nothing in the pool's match compared credentials. ADR-1674 left it as not
done.

Measured with curl 8.24.0 (`byo-curl`, MIT Kerberos) against Apache's `mod_auth_gssapi`, after `--negotiate -u :`:

| Second request | curl 8.24.0 |
|---|---|
| no credentials; `-u a:b`; `-u :`; `--digest -u :`; `--negotiate` without `-u`; `--negotiate -u x:` | new connection |
| the same with another `--service-name`, `--sasl-authzid` or `--oauth2-bearer` | new connection |
| `--negotiate -u :`; `--anyauth -u :`; the same with `--login-options`; `--negotiate` with `http://:@host/` or `http://@host/` | reuses |

A connection no token was sent on serves any request, `--negotiate` included. When both an authenticated and a plain
connection are idle, a request the authenticated one serves takes it. A page that needs no authentication ties the
connection too: the token sent does it, not the answer. For a forward proxy and for a tunnel, a connection opened with
`--proxy-negotiate -U :` is reused by `--proxy-negotiate` and `--proxy-anyauth` with the same `-U`, never by
`--proxy-basic -U :`. curl 8.21.0, the last measured with NTLM, reuses an NTLM connection only for the same credentials,
whatever their scheme; after a proxy's NTLM, `--proxy-basic` with the same `-U` reuses.

## Decision

- `HttpRequestIdentity` (`Curl.Protocol.Abstractions`) holds what is compared, by value and with case: user name,
  password, domain, bearer token, service name and SASL authorization identity. No credential differs from an empty
  one. Its `ToString` writes no value.
- `ConnectTarget.RequestIdentity` and `AllowsNegotiate` tell the pool who the request acts as.
- The HTTP handler calls `IConnection.MarkAuthenticatedAs` just before it sends an `Authorization` its authenticator
  made with Negotiate or NTLM, and `MarkProxyAuthenticatedWithNegotiate` for a forward proxy's Negotiate.
  `ConnectResult.IsProxyAuthenticatedWithNegotiate` says it for a tunnel. The pool's entry keeps the marks until the
  connection closes.
- `PoolingConnector` hands a marked connection, idle or multiplexed, only to a target of the same identity, which for
  Negotiate must also allow Negotiate; for the proxy, only when `PoolingConnector.ProxyAuthSchemes` includes it. The
  proxy's credential was already part of the pool key. It looks for a marked match before a plain one.
- A target that names no identity never gets a marked connection.

## Consequences

- An NTLM exchange that ends in a `401` leaves the connection marked, where curl 8.21.0 reuses it for a request
  without credentials. Curl opens one connection more and never shares an identity.
- The result of a QUIC connection through a proxy does not say how its CONNECT-UDP was answered, so one opened while
  Negotiate is allowed for the proxy counts as authenticated by it. This is stricter, not measured.
- A connection already shared by two multiplexed transfers when one of them sends a token stays shared until both end.
- Not done here: curl 8.24.0 closes a connection whose `401` carries the final token (`Negotiate failed after a token was
  sent, closing connection`, measured); Curl keeps it, tied to its identity, so upstream case test4702 still fails. curl
  8.24.0 sends no Negotiate token beside an `-H Authorization`; Curl sends both, so it marks the connection.
- curl 8.24.0 also opens a new connection when `--delegation` differs, for requests without credentials
  too. That is a comparison of configuration, not of identity, and is not done here.

Amended by ADR-1757 (BL-7076): the last two points are done.
