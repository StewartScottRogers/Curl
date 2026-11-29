# ADR-1489: An ftp URL is forwarded through an HTTPS proxy as through an HTTP one

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6126).

## Context

`RoutingFtpProtocolHandler` (ADR-0323) forwarded an `ftp` URL only through an `Http` or `Http10`
proxy, and tunnelled FTP through an HTTPS one. Real curl 8.22.0 (Schannel, measured on Windows with
`Record-CurlExchange.ps1 -Tls`) sends a TLS proxy, without `-p`, an absolute-form request
(`GET ftp://example.test/ HTTP/1.1`, `Host: example.test:21`, `Proxy-Connection: Keep-Alive`), and
prints `%{scheme}` `https`, also when the proxy cannot be resolved (`5|https`).

## Decision

- An `ftp` URL through an `Https` proxy without `-p` goes to the HTTP handler, which already
  connects to the proxy over TLS and sends the absolute-form request.
- Its result names `https` as `TransferResult.ConnectionScheme` (ADR-1485); through `Http` and
  `Http10` it stays `http`.
- `CURLOPT_PROXY_TRANSFER_MODE` appends `;type=` through an HTTPS proxy too. It has no command-line
  option, so this was not measured; curl's `http_target` (`lib/http.c`) treats an HTTPS proxy
  without a tunnel as it treats an HTTP one.

The rule is the same on every platform: it is libcurl's routing, not the TLS backend's.

## Consequences

`-p`, a SOCKS proxy and an `ftps` URL still talk FTP to the server, tunnelled when there is a proxy.
