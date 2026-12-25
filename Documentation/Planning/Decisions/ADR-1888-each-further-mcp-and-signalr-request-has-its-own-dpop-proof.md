# ADR-1888: Each further `mcp` and `signalr` request has its own `--dpop` proof, under its HTTP origin's nonce

- Status: Accepted; amends ADR-1832
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7252)

## Context

The `--dpop` hook proves a transfer's first request. The `mcp` handler sent that proof again on its notifications,
`tools/list` and `DELETE`, and the `signalr` handler on a redirected negotiate and on the WebSocket `GET`: the same `jti`,
and for the `GET` and a redirect the wrong `htm` or `htu` (RFC 9449 section 4.2).

## Decision

- Both handlers sign every request after the first through the transfer's request signer (ADR-1454), as the gRPC handler
  does: `mcp` with the transfer's URL and the request's method, `signalr` with the URL it connects to.
- The hook keeps a server's `DPoP-Nonce` under the HTTP origin (`http` or `https`, host, port) rather than the URL's own
  scheme, so the `signalr` transfer and the `ws` request its handler makes next share it.
