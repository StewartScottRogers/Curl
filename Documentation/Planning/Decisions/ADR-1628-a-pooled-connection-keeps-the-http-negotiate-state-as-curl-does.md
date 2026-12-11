# ADR-1628: A pooled connection keeps the HTTP Negotiate state, as curl does

- Status: Accepted
- Date: 2026-12-11
- Decided by Claude under Stewart's delegation (BL-6730, STD-452 c).

## Context

curl 8.23.0 keeps HTTP Negotiate state on the connection (`conn->http_negotiate_state` and the flags of its
`negotiatedata`), not on the transfer (`lib/http_negotiate.c` `Curl_output_negotiate` and `Curl_input_negotiate`,
`lib/http.c` `http_check_auth_closure` and the `Persistent-Auth:` header). A request that carries a token makes the
state `DONE`; a final response other than 401 makes it `SUCC`; a 401 Negotiate challenge makes it `RECV`, and one
carrying a token means the exchange took more than one request. On the next request with Negotiate picked, a `SUCC`
connection either cleans the context up, writes `* Curl_output_negotiate, no persistent authentication: cleanup existing
context` and sends a new token (the exchange took one request), or sends no `Authorization` at all (it took more, or
`Persistent-Auth: true` said so). A new connection starts at `NONE`.

Measured on Linux with curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`) against `curlreview/krb5-kdc:1` and
`curlreview/apache-gssapi:1`: `--negotiate -u : -L http://web.test.local/negotiate` (301 to `/negotiate/` on the reused
connection), and two URLs on one command line, both print the cleanup line right after `Reusing existing http:
connection`. Curl printed neither, because its HTTP handler kept no Negotiate state between requests.

## Decision

`IConnection` gains a default member `NegotiateState` (`HttpNegotiateConnectionState?`, null by default) in
`Curl.Protocol.Abstractions`: a small mutable holder of curl's stage (`HttpNegotiateStage`: None, Done, Received,
Succeeded) and its four flags. `PooledConnection` gives the instance its `PoolEntry` owns, so every lease of the
underlying connection, within a transfer or across transfers, sees the same state, and a new connection starts afresh.
The HTTP handler (`HttpProtocolHandler.NegotiatePersistence.cs`) moves it for the origin as curl does: before a request
Negotiate is picked for, after each response header (`Persistent-Auth`, a 401's Negotiate challenge, with curl's
`Negotiate: noauthpersist -> N, header part: ...` and `Negotiate auth restarted` lines), and after the final head.

The logic is platform-neutral: curl's SSPI build runs the same `http_negotiate.c`. On this Windows machine the System32
curl 8.23.0 makes no token for a loopback stand-in (`SEC_E_NO_CREDENTIALS`), its state stays `NONE` and it prints no
cleanup line across a reused redirect, and Curl prints none there either.

Only the origin is followed; a proxy's Negotiate state (`proxy_negotiate_state`) is not, and a connection wrapped above
the pool by the libcurl socket callbacks (`SocketCallbackConnection`) keeps none, so its requests behave as before.

## Consequences

- `-v` matches curl's cleanup line on a reused connection, and a connection whose Negotiate authentication persists
  (an IIS `Persistent-Auth: true`, or a multi-leg SPNEGO exchange) sends no `Authorization` on its later requests.
- Connection fakes keep no state unless a test gives one, so every existing test runs as before.
- `Persistent-Auth` handling follows curl's source and is pinned by unit tests; Apache does not send the header, so it
  was not measured against a live server.
