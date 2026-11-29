---
id: BL-6136
title: tftp through a SOCKS proxy given by name prints no resolve or DNS cache -v lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6124]
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitLibrary/EngineComposition.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs, Curl.Networking.UnitLibrary/PoolingConnector.cs, Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitTests/TcpConnectorTests.ReportResolve.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Original.Protocol.Tftp.UnitLibrary/CLAUDE.md]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6136 — tftp through a SOCKS proxy given by name prints no resolve or DNS cache -v lines

## Goal

A `tftp` transfer through a SOCKS proxy prints curl's resolve and DNS cache `-v` lines for the proxy.

## Context

Found while doing BL-6124. Measured on Windows with curl 8.22.0 (Schannel):

- `curl -sS -v -x socks5h://localhost:1 tftp://127.0.0.1:1/x` prints
  `* Host localhost:1 was resolved.`, `* IPv6: ::1` and `* IPv4: 127.0.0.1` before
  `*   Trying [::1]:1...`. Curl starts at the `Trying` line.
- `curl -sS -v -x socks5://127.0.0.1:1 tftp://127.0.0.1:1/x tftp://127.0.0.1:1/y` prints
  `* Hostname 127.0.0.1 was found in DNS cache` before the second transfer's `Trying` line. Curl does not.

The proxy is opened in `TftpProtocolHandler.FailThroughSocksProxyAsync` over the numbered
datagram connector `EngineComposition` gives the handler.

## Acceptance criteria

- [x] Both commands above print real curl's `-v` lines, the debug build's warning lines aside.
- [x] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- touches widened: the DNS cache and these `-v` lines belong to `TcpConnector`, so it and
  `PoolingConnector` gained `ReportResolveAsync`, with its test file and the two libraries'
  `CLAUDE.md`. No task in Doing on the shared branch named them.
- Design and its cost (the proxy's name is looked up twice on its first transfer): ADR-1498.
- Measured again with curl 8.22.0: the second of two transfers through `socks5h://localhost:1`
  writes `Hostname localhost was found in DNS cache` and then the resolve lines.
  `Curl.Console`'s `curl.exe` wrote the same lines as real curl for that command and for the
  `socks5://127.0.0.1:1` one, the debug build's warning lines aside.
- `Measure-CodeQuality.ps1` over Tftp, Engine and Networking: 0 failing members. Fast tests:
  115 test projects passed, none failed.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 407d9725 30d6daac d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. tftp through a SOCKS proxy writes curl's resolve and DNS cache -v lines for the proxy
