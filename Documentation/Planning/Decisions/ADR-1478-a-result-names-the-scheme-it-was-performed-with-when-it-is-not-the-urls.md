# ADR-1478: A result names the scheme it was performed with when it is not the URL's

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6098).

## Context

An `ftp` URL forwarded through an HTTP proxy is performed by the HTTP handler
(`RoutingFtpProtocolHandler`, ADR-0323). Real curl 8.22.0 (Schannel, measured on Windows) prints
`%{scheme}` `http` for it, whether the proxy answers, refuses the connection (`7|http`) or cannot be
resolved (`5|http`). With `-p`, a SOCKS proxy or an `ftps` URL it prints the URL's scheme. Curl
printed `ftp`: `TransferInfoFromReport` read the scheme from the URL alone, and an unresolved proxy
leaves nothing in the report that tells a forwarded transfer from any other.

## Decision

`TransferResult.ConnectionScheme` names the scheme of the protocol a transfer was performed with
when it is not the URL's, and is `null` otherwise. `RoutingFtpProtocolHandler` sets it to `http` on
every result of a forwarded transfer. `TransferInfoFromReport` answers it for `%{scheme}`,
`CURLINFO_SCHEME` and `CURLINFO_PROTOCOL` (`CURLPROTO_HTTP`), with or without a report.

It is on the result, not the report, because a failed connect may have no report, and only the
handler that routes the transfer knows how it was routed; working it out again from the options in
the console and the engine would state the routing rule twice.

## Consequences

An HTTPS proxy is not covered: real curl prints `https` for an `ftp` URL through one, and Curl
tunnels FTP through it instead of forwarding (filed separately).
