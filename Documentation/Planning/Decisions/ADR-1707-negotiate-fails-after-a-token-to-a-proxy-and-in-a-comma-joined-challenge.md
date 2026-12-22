# ADR-1707: Negotiate fails after a sent token at a proxy and in a comma-joined challenge as it does at the origin

- Status: Accepted
- Date: 2026-12-22
- Task: BL-6998
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-21 (STD-527) found curl 8.24.0's `Negotiate failed after a token was sent,
closing connection` missing when the 401's challenge was `Basic realm="x", Negotiate`, and for every
`--proxy-negotiate` request. The first looped to `Maximum (50) redirects followed`; the second reused the refused
connection. The finding's measurements were repeated with `curlimages/curl:8.24.0`, an MIT KDC and a mock that
refuses every request:

| Refusal of a request that sent a token | `-v` | Then |
|---|---|---|
| 401, or a forward proxy's 407 | closing line before the challenge header, after any `gss_init_sec_context() failed` line | connection shut down; `401 1` / `407 1` per URL |
| a CONNECT's 407 | closing line (after any GSS line) after the challenge header; no `Ignore N bytes of response-body` | exit 7 `CONNECT tunnel failed, response 407`; under `-f`, exit 22 `HTTP response code said error` |

`Proxy auth using Negotiate with user ''` goes before such a CONNECT, also when the context made no token.

## Decision

- A challenge is Negotiate's wherever curl finds it: the header value split at commas
  (`HttpNegotiateConnectionState.NegotiateTokenIn`).
- A forward proxy exchange that sends a Negotiate token gets a `HttpNegotiateConnectionState` of its own, at `Done`.
  Its bare 407 challenge, or a token the context cannot take, fails it and the connection is not kept. No state is
  kept on the connection for the proxy: every request to it already sends a new token.
- A CONNECT steps Negotiate before it writes the reply head, holding the lines, and writes them after the
  `Proxy-Authenticate` line.

## Consequences

- curl also tracks a proxy's state across the requests of one connection: its `Curl_output_negotiate, no persistent
  authentication` line for a second request to a proxy is still not written. That is filed as its own task.
- A CONNECT over an HTTP/2 proxy and CONNECT-UDP are unchanged.
