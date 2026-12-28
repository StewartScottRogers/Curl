---
id: BL-7555
title: Close the proxy connection when an HTTP/2 CONNECT-UDP tunnel is cancelled
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2UdpTunnel.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7555 — Close the proxy connection when an HTTP/2 CONNECT-UDP tunnel is cancelled

## Goal

A CONNECT-UDP tunnel over HTTP/2 that times out or is cancelled leaves no proxy connection open.

## Context

Found by the shift-end review (ADR-0710) of 832c1f30ea...3edc6eb562 on 2026-12-28 (error handling reviewer), by reading. `OpenHttp2UdpTunnelAsync` disposes the connection only for `Http2ProxyConnectFailedException`. With `--proxy-http2 --http3 --connect-timeout 2` and a proxy that never answers the CONNECT, the exit code 28 is right but the TLS connection stays open, which adds up in `Curl.Api`, `Libcurl` and `Curl.Mcp`. `TcpConnector.Http2ProxyTunnel.cs` and `RequestUdpTunnelAsync` dispose for every exception.

## Acceptance criteria

- [x] Every way out of `OpenHttp2UdpTunnelAsync` but success disposes the connection.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

`OpenHttp2UdpTunnelAsync` disposes the proxy connection whenever no tunnel opens, then rethrows, as `TcpConnector.Http2ProxyTunnel.cs` does. A `finally` with an `await` was tried first and failed the branch gate on compiler-made branches.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 8966516e 40307d67 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52391177585 passed
