# ADR-2027: --ssh-jump and --wireguard carry proxies, --connect-to and --resolve

- Status: Accepted
- Date: 2026-12-28
- Changes: `ConnectTarget.Host` and `Port` gain validating `init` accessors, so a routed copy keeps every other property.
- Task: BL-7237
- Decision: Decided by Claude under Stewart's delegation
- Amends: [ADR-1814](ADR-1814-ssh-jump-and-wireguard-refuse-a-socks-proxy-or-connect-tunnel.md)

## Context

ADR-1814 refused a SOCKS proxy or `CONNECT` tunnel under either option, because the exchanges live in `TcpConnector` and could
not run over a connection an extension opened. `--connect-to` and `--resolve` were ignored for the tunnelled server without a
word.

## Decision

- `ConnectTarget.OpenFirstHop` lets a connector open the connection to the proxy in place of `TcpConnector`'s lookup and dial.
  The tunnel connectors set it and hand the target to curl's connector, so the SOCKS, `CONNECT`, HTTPS-proxy and HTTP/2-proxy
  behaviour is curl's own. The proxy's name is looked up at the far side of the tunnel.
- `TunnelRouting` (Curl.Networking) applies `--connect-to` and then `--resolve` to the address asked of the tunnel; TLS still
  names the URL's host. `--resolve` also gives the address of the proxy and, under `--ssh-jump`, still of the jump host.
- Refused by name with exit 4 (`NotBuiltIn`, as ADR-1557 refuses what a scheme cannot honour), before anything is opened:
  `socks4://` or `socks5://` for a host name (curl looks the name up on this computer, outside the tunnel), a proxy on a Unix
  domain socket, and `--http3-only` through an HTTP or HTTPS proxy.
- Through a SOCKS proxy, `--http3-only` fails with curl's own exit 3 `HTTP/3 is not supported over a SOCKS proxy`
  (measured, curl 8.24.0), which the HTTP handler gives before any connector is asked. `--http3` goes over TCP, through
  the proxy, under either option (BL-7570).
- `--preproxy` stays refused with exit 2 as ADR-1814 decided.

## Consequences

A command line that was exit 7 for its proxy now runs. Not measured against a real jump host or WireGuard peer.
