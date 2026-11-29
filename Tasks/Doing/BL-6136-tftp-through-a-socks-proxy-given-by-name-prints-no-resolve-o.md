---
id: BL-6136
title: tftp through a SOCKS proxy given by name prints no resolve or DNS cache -v lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6124]
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitLibrary/EngineComposition.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs]
requirement: none
created: 2026-11-28
completed:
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

- [ ] Both commands above print real curl's `-v` lines, the debug build's warning lines aside.
- [ ] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 407d9725 30d6daac d08bff81 3d836d5e.
