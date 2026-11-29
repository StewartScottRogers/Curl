# ADR-1498: A TFTP transfer's SOCKS proxy is reported through the TCP connector's DNS cache

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6136)

## Context

Measured on Windows with curl 8.22.0 (Schannel):
`curl -sS -v -x socks5h://localhost:1 tftp://127.0.0.1:1/x tftp://127.0.0.1:1/y` writes
`Host localhost:1 was resolved.`, `IPv6: ::1` and `IPv4: 127.0.0.1` before `  Trying [::1]:1...`,
and the second transfer writes `Hostname localhost was found in DNS cache` before the same lines.
For an IP address proxy only the second transfer writes anything, the DNS cache line.

Curl resolves the proxy by opening a UDP channel to it and closing it unused (BL-6103). The UDP
connector keeps no DNS cache and takes no transfer events. Both belong to `TcpConnector`, which
already writes these lines for a TCP connect.

## Decision

- `TcpConnector.ReportResolveAsync` resolves a name through its DNS cache and reports curl's lines,
  dialling nothing. `PoolingConnector.ReportResolveAsync` forwards to it, and reports nothing over
  any other inner connector.
- `TftpProtocolHandler.ReportSocksProxyResolve`, which reports nothing by default, is called once
  the proxy's channel has opened, before the `Trying` line. The engine sets it to the pool's
  method.
- The UDP channel is still what decides the result, so exit 5 and the other failures are unchanged,
  and a name that does not resolve writes no line from the TCP connector.

## Consequences

- The proxy's name is looked up twice on its first transfer: by the UDP connector, then by the TCP
  connector, which caches it for every later TCP or TFTP transfer of the run.
- A host that puts another connector between the pool and the engine's handlers, or beneath the
  pool (a `Libcurl` handle with socket or prerequest callbacks), writes no resolve line, as before.
- Giving the UDP connector its own view of the DNS cache would make one look-up, but would copy the
  cache's rules and `-v` lines into a second connector.
