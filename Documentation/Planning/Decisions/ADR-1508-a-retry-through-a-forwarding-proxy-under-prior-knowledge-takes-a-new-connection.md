# ADR-1508: A retry through a forwarding proxy under HTTP/2 prior knowledge takes a new connection

- **Status:** Accepted
- **Date:** 2026-11-29
- **Decided by:** Decided by Claude under Stewart's delegation (BL-6155)

## Context

`--http2-prior-knowledge` is ignored for a forwarding proxy, which is spoken HTTP/1.x (BL-6152),
and the pool refuses that connection to a later transfer that asks for prior knowledge
(ADR-1491). A request repeated within one transfer still went out on the same connection.

Measured with curl 8.18.0's nghttp2 build (`Record-CurlExchange.ps1 -HoldOpenMilliseconds`,
`-v -x http://127.0.0.1:P --http2-prior-knowledge http://a/`):

- A proxy Digest `407`, a server Digest `401` and a `-L` `302` each end with
  `Connection #0 to host ... left intact`, `Issue another request to this URL`,
  `Hostname 127.0.0.1 was found in DNS cache`, a second connect,
  `Ignoring HTTP/2 prior knowledge due to proxy` and `using HTTP/1.x`.
- `--proxy-ntlm` answered with a Type 2 challenge reconnects the same way and sends **Type 1
  again**; it never sends Type 3. Against a proxy that keeps challenging it loops until `-m`, or
  until `--max-redirs` ends it with `Maximum (2) redirects followed` and exit 47.
- A `417` to an `Expect: 100-continue` request is resent on a new connection.

## Decision

Do the same. `HttpProtocolHandler` never repeats a request on the connection when it ignores
prior knowledge for the request's forwarding proxy. When such an exchange sent an NTLM Type 1
message, to the proxy or the origin, and drew the Type 2 challenge, the retry sends the Type 1
value again without asking the authenticator for a Type 3, and counts toward the redirect limit
like every other authentication retry.

NTLM through such a proxy therefore cannot succeed against a real server. That is curl's
behaviour, and a drop-in replacement keeps it.

## Not measured

A Negotiate handshake of more than one leg on this route needs a Kerberos or SPNEGO server;
Curl sends the authenticator's next token on the new connection.
