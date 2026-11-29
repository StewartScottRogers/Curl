# ADR-1507: The curl tool sends no `--proxy-header` in the CONNECT of a URL that is not `http` or `https`

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6154).

## Context

Real curl (Schannel, Windows, measured with `Record-CurlExchange.ps1`) was given
`-sS -p --proxy-header "X-P: 2" -H "X-A: 1" -x http://127.0.0.1:PORT <scheme>://example.test/f`, the proxy
answering `403`. Every run exits 7. The `CONNECT` carries `X-P: 2` for `http` and `https` only. For `ftp`,
`ftps`, `ws`, `wss`, `gopher`, `gophers`, `dict`, `telnet`, `smtp`, `pop3`, `imap`, `ldap`, `mqtt` and
`rtsp` it carries `Host`, `User-Agent` and `Proxy-Connection: Keep-Alive` alone. The tool hands libcurl the
proxy headers according to the transfer's URL scheme.

Curl builds one connector, with one set of `CONNECT` headers, for each option group, and one group can
hold URLs of different schemes.

## Decision

- `ProxyEndpoint.SendsNoCustomConnectHeaders` says a tunnel through that proxy carries no custom header
  line; the connector's `HttpProxyTunnel` then uses none of `HttpProxyTunnelOptions.ProxyHeaders`, so none
  replaces or removes one of curl's own headers either.
- `Curl.Console`'s `ToolConnectHeaderRule` sets it on a transfer's proxy when the URL is of one of curl's
  schemes other than `http` and `https`: those measured, and `imaps`, `ldaps`, `mqtts`, `pop3s`, `smtps`,
  `file`, `scp`, `sftp`, `smb`, `smbs` and `tftp` by the same rule.
- The transfer's first URL decides: a redirect hop's proxy is marked as the first one's is, as the tool sets
  its options once for a transfer (ADR-1506).
- A URL of a scheme curl does not serve (an extension's) keeps the headers: the user asked for them, and
  curl has no behaviour to match.
- A library handle (`Libcurl`, `Curl.Api`) is unchanged: its proxy headers go in every `CONNECT`, as in
  libcurl.

The flag is on the proxy rather than on `ConnectTarget` because every handler already copies the transfer's
proxy onto each target it connects, FTP's data connections included, so no handler changes. The rule is the
tool's, so it is the same on every platform.

## Consequences

An extension that connects through the transfer's proxy sees the flag unset and sends the headers.
