# ADR-1720: A CONNECT-UDP tunnel reaches its proxy through the pre-proxy, and HTTP/3 behind one is refused

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7107. Amends ADR-0144, ADR-0223, ADR-0250, ADR-1546 and ADR-1716.

## Context

With `--preproxy socks5h://...` and `-x http://...`, `TcpConnector` opened a CONNECT-UDP tunnel by dialling the HTTP proxy itself,
so that proxy saw the address the pre-proxy was given to hide. Measured on 2026-12-22 with the built `curl.exe` against a stand-in
for each proxy: `--http3-only` and `--http3` sent their CONNECT-UDP request straight to the HTTP proxy.

curl 8.24.0 (curl.se's Windows build, ngtcp2 1.27.0), run against the same stand-ins, never opens that tunnel:

| Options, with both proxies and an `https://` URL | curl 8.24.0 |
|---|---|
| `--http3-only` | exit 3, `HTTP/3 is not supported over a SOCKS proxy`, also a `-v` line; nothing is dialled |
| `--http3` | the same `-v` line, then a CONNECT over TCP through both proxies; a refused CONNECT is exit 7 with its own text |

Measured the same way with only a SOCKS proxy (`-x` or `--preproxy`), with a Unix domain socket (exit 96) and with an `http://` URL: every `--http3-only`
refusal prints its `-v` line and no `closing connection` line, where the older builds of ADR-0144 and ADR-0223 printed `closing connection #-1`; and `--http3`
that then fails over TCP or the Unix socket prints that failure's own text, where it printed the refusal's.

The tunnels of Curl's own extensions (`coap://`, `coaps://`, `dns://`, `webtransport://`, `--dns-over-quic`) have no counterpart in curl.

## Decision

- **HTTP/3 behind a pre-proxy is refused as curl refuses it**, in `TcpConnector.ConnectMultiplexedAsync`, before any dial. The result
  is `MultiplexedConnectResult.RefusedBeforeOpening`, which numbers no connection, so no `closing connection` line follows.
- **The other HTTP/3 refusals follow 8.24.0 too**: no `closing connection #-1` line, and a failed `--http3` keeps its own message.
- **An extension's CONNECT-UDP tunnel goes through both proxies**, as a CONNECT tunnel does: the pre-proxy is dialled and asked for
  the HTTP or HTTPS proxy, and the proxy's TLS and the CONNECT-UDP request run inside. A pre-proxy that fails ends it; the HTTP proxy
  is never dialled directly.
- **`--dns-over-quic` no longer refuses the combination** (ADR-1716).
- **A SOCKS5 proxy or pre-proxy given as a Unix domain socket** (`socks5h://localhost/path`) is dialled at that socket here too; its
  port on `localhost` was dialled before. A relay it names at an unspecified address is reached on this machine's loopback address.

## Consequences

- `--http3 --preproxy ... -x http://...` now reaches the server over TCP, and `--http3-only` with them fails.
- All proxy dials share `DialProxyThroughFirstHopAsync` or `DialFirstHopAsync`, so a new kind of tunnel cannot skip the first hop.
