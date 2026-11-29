---
id: BL-6139
title: Draw curl's meter as the CONNECT request is sent, and its -# spinner for a failed tunnel
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6131]
touches: [Curl.Console/CurlCommandRunner.cs, Curl.Console.UnitTests/CurlCommandRunnerTunnelMeterTimingTests.cs, Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Curl.Networking.UnitTests/TcpConnectorTunnelMeterTimingTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6139 — Draw curl's meter as the CONNECT request is sent, and its -# spinner for a failed tunnel

## Goal

A transfer through an HTTP proxy's CONNECT tunnel draws its progress meter or `-#` bar when curl does: as the CONNECT request is sent.

## Context

Found by BL-6131 (ADR-1497), measured on Windows against curl 8.21.0 Schannel with `Record-CurlExchange.ps1 -Script`, `-p -x <proxy>`: under `-v` curl writes the meter's header and zero row between the CONNECT request lines and the proxy's `< HTTP/1.1 ...` lines; when the proxy never answers (`-m 1`) curl still draws them before `curl: (28)`; under `-#` a failed tunnel writes `\r#=#=#` padded with spaces, then `curl: (N)`. Curl draws the meter after the failure's `-v` lines, none for an unanswered CONNECT, and no `-#` bar. Widen `touches` if the connector needs a new report to the progress sink.

## Acceptance criteria

- [ ] The stderr bytes of the three cases above match curl's for `https://` and `imaps://` on Windows, timing figures apart.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins them (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 73b902ee 074e02de 3d836d5e.
