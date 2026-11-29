---
id: BL-6154
title: Send no --proxy-header in the CONNECT request of an ftp URL tunnelled with -p, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6150]
touches: [Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs, Curl.Engine.UnitLibrary/EngineComposition.Transports.cs, Curl.Console/CurlComposition.cs, Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Curl.Networking.UnitLibrary/HttpProxyTunnelOptions.cs, Curl.Protocol.Abstractions.UnitLibrary/ConnectTarget.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpProtocolHandler.cs, Curl.Console.UnitTests/FtpTunnelProxyHeaderTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] The command line above sends the `CONNECT` request real curl sends and exits as it does.
- [ ] An `http` URL under `-p --proxy-header` still sends the line in its `CONNECT`.
- [ ] Focused unit tests in `Curl.Console.UnitTests` pin both (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: f9e21c5e 86419269 866a6c5d d08bff81 3d836d5e.
