---
id: BL-6154
title: Send no --proxy-header in the CONNECT request of an ftp URL tunnelled with -p, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6150]
touches: [Curl.Console/ToolConnectHeaderRule.cs, Curl.Console/CurlCommandRunner.BodyTransfer.cs, Curl.Console/CurlCommandRunner.Upload.cs, Curl.Console/CLAUDE.md, Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Curl.Networking.UnitLibrary/HttpProxyTunnelOptions.cs, Curl.Networking.UnitTests/HttpProxyTunnelTests.cs, Curl.Protocol.Abstractions.UnitLibrary/ProxyEndpoint.cs, Curl.Console.UnitTests/FtpTunnelProxyHeaderTests.cs, Documentation/Planning/Decisions/ADR-1506-the-curl-tool-sets-no-http-version-proxy-header-http09-or-sigv4-value-for-an-ftp-url.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6154 — Send no --proxy-header in the CONNECT request of an ftp URL tunnelled with -p, as curl does

## Goal

The `CONNECT` request of an `ftp` URL tunnelled with `-p` carries no `--proxy-header` line, as curl's does, while an `http` URL in the same option group still sends it.

## Context

Measured while doing BL-6150 (2026-11-29, Windows, real curl 8.23.0, `Record-CurlExchange.ps1`):
`-sS -p --proxy-header "X-P: 2" -H "X-A: 1" -x http://127.0.0.1:PORT ftp://example.test/f`, answered
`403`, sends `CONNECT example.test:21 HTTP/1.1`, `Host`, `User-Agent` and `Proxy-Connection: Keep-Alive`
only, and exits 7. Curl sends the same plus `X-P: 2`. The tool sets the proxy headers by the URL's
scheme (ADR-1506), but the `CONNECT` headers come from `EngineComposition.CreateProxyTunnelOptions`,
built once per option group, so the tunnel has to learn the scheme per connection. The files in
`touches` are where the headers pass; narrow or widen them once the design is chosen. Measure the
other non-HTTP schemes under `-p` too.

## Acceptance criteria

- [x] The command line above sends the `CONNECT` request real curl sends and exits as it does.
- [x] An `http` URL under `-p --proxy-header` still sends the line in its `CONNECT`.
- [x] Focused unit tests in `Curl.Console.UnitTests` pin both (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 on Windows with `Record-CurlExchange.ps1`
  (`-sS -p --proxy-header "X-P: 2" -H "X-A: 1" -x http://127.0.0.1:PORT <scheme>://example.test/f`, answered
  `403`; every run exits 7). Only `http` and `https` send `X-P: 2`; `ftp`, `ftps`, `ws`, `wss`, `gopher`,
  `gophers`, `dict`, `telnet`, `smtp`, `pop3`, `imap`, `ldap`, `mqtt` and `rtsp` do not. `smb` is disabled
  in that build (exit 1). Without `-p`, `smtp`, `ws` and `gopher` tunnel anyway and Curl now matches real
  curl 8.23.0 byte for byte but for the version number, as do `ftp`, `http`, `smtp` and `ws` under `-p`.
- Design (ADR-1507): `ProxyEndpoint.SendsNoCustomConnectHeaders`, set on the transfer's proxy by
  `Curl.Console`'s `ToolConnectHeaderRule` and honoured by `HttpProxyTunnel`. It is on the proxy, not on
  `ConnectTarget`, because every handler already copies the transfer's proxy onto its targets, so no
  handler changes and FTP's data connection is covered. The transfer's first URL decides, redirects
  included; extension schemes keep the headers; the library is unchanged.
- `touches` changed from the filed guess to the files the design needs; no other task in Doing named any.
- Quality: `Measure-CodeQuality.ps1` for Curl.Console, Curl.Networking.UnitLibrary and
  Curl.Protocol.Abstractions.UnitLibrary reports 0 failing members. The full `-Library` run was still in
  the extension test projects after 50 minutes, too slow for the shift deadline, so it was stopped and
  scored with `-SkipTestRun` over the Curl.Console.UnitTests, Curl.Networking.UnitTests and
  Curl.Protocol.Abstractions.UnitTests reports.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: f9e21c5e 86419269 866a6c5d d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. ftp and curl's other non-HTTP URLs send no --proxy-header in their CONNECT (ADR-1507)
