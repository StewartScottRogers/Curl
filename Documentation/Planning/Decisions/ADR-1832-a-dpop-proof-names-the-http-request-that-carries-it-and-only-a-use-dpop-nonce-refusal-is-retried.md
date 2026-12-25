# ADR-1832: A `--dpop` proof names the HTTP request that carries it, and only a `use_dpop_nonce` refusal is retried

- Status: Accepted; amends ADR-1145 and ADR-1439
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7200, EXT-271, EXT-276)

## Context

The `--dpop` hook took `htm` from curl's options and `htu` from the URL as typed, except for gRPC, so a proof for `mcp`,
`signalr`, `socketio` or `ws` named a scheme that is no HTTP target URI (RFC 9449 section 4.2) and often the wrong method or
path. It also retried every 400 or 401 that brought a new `DPoP-Nonce`, so a POST refused for another reason was sent twice.

## Decision

- Each scheme carried by HTTP has its HTTP scheme, and, where its handler chooses them, the method and path of its first
  request: `mcp` POST; `signalr` POST to `<path>/negotiate`; `socketio` GET `/socket.io/`; `mqtt5+ws` GET `/mqtt`;
  `webtransport` CONNECT; `ws` `-X`'s method, else HEAD under `-I`, else GET. The TLS forms are the same over `https`.
  The default port of the HTTP scheme is left out.
- A refusal is retried only when it demands a nonce and brings a new one: a 401 whose `WWW-Authenticate` names
  `error="use_dpop_nonce"` (a resource server, section 9), or a 400 whose JSON body has `"error":"use_dpop_nonce"` (an
  authorization server, section 8). A `DPoP-Nonce` header alone only supplies the next request's nonce.

## Consequences

- A server that sends a nonce with a 400 or 401 but never names `use_dpop_nonce` is no longer retried, as RFC 9449 has it.
- With `-f` a token endpoint's 400 has no body written, so it is not retried.
- The further requests of the `mcp` and `signalr` handlers still carry the first request's proof; only the gRPC handler signs
  each of its own (ADR-1454). Filed as a follow-up task.
