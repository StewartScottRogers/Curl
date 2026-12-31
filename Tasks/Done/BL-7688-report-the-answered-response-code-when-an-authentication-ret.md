---
id: BL-7688
title: Report the answered response code when an authentication retry's connect fails through a SOCKS proxy
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-31
completed: 2026-12-31
---
# BL-7688 — Report the answered response code when an authentication retry's connect fails through a SOCKS proxy

## Goal

An --anyauth retry whose second connect fails through a SOCKS proxy prints the answered status in %{http_code}, as curl 8.24.0 does.

## Context

Regression from BL-7639: TransferReport.FailedInTunnelConnect was also set for SOCKS proxies, which send no CONNECT, so %{http_code} printed 000 where curl prints 401. HttpProtocolHandler.Connecting.cs, FailedConnectReport.

## Acceptance criteria

- [x] Unit tests pin 401 for a second connect that fails through each SOCKS kind, and 000 through each HTTP proxy kind.
- [x] `dotnet build` and the fast tests are green.

## Notes

Cause: the flag required any proxy. It now requires an HTTP-kind proxy (Http, Http10, Https). Measured curl 8.24.0 against loopback servers: SOCKS4 and SOCKS5, second connect silent in the SOCKS exchange, closed there, or silent in the TLS handshake, all print 401 with num_connects 2; a followed 302 keeps 302; an HTTP proxy's CONNECT tunnel prints 000. The built Curl prints the same. No ADR: it restores curl's measured behaviour.

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-31: Doing -> Backlog. Filling in the body before claiming again
- 2026-12-31: Backlog -> Doing. Criteria at claim: 0041395e d265299d.
- 2026-12-31: Doing -> Done. Build and fast tests passed in CI run 52938916958.
