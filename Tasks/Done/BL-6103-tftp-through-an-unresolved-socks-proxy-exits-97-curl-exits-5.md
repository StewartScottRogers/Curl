---
id: BL-6103
title: tftp through an unresolved SOCKS proxy exits 97; curl exits 5
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EndPointRecordingDatagramConnector.cs, Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs, Curl.Engine.UnitLibrary/EngineComposition.cs, Curl.Original.Protocol.Tftp.UnitLibrary/CLAUDE.md, Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6103 — tftp through an unresolved SOCKS proxy exits 97; curl exits 5

## Goal

`tftp` through a SOCKS proxy whose name does not resolve ends as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows). `curl -x socks5://nonexistent.invalid:1 tftp://127.0.0.1:1/x` exits 5 with real curl 8.22.0 and 97 with Curl, which also reports every `%{time_*}` as 0. The files in touches are a starting point: widen them to where the datagram proxy is chosen.

## Acceptance criteria

- [x] The command above ends with real curl's exit code and stderr line.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The SOCKS refusal is in `TftpProtocolHandler`, so the fix is there; ADR-1480 records it.
- Measured with curl 8.22.0: all four SOCKS kinds exit 5
  `curl: (5) Could not resolve proxy: nonexistent.invalid`, with or without a file name;
  a control code in `-u` still wins with exit 43; a resolvable proxy stays exit 97.
- Widened `touches` to `EngineComposition.cs` (passes the handler a datagram connector with
  no end-point recorder, so `%{remote_ip}` stays empty as curl's), the TFTP library's
  `CLAUDE.md` and `TftpHttpProxyTests.cs`. No task in Doing named them.
  `EndPointRecordingDatagramConnector.cs` and `UdpDatagramConnector.cs` needed no change.
- The built curl now matches the exit code, stderr line and the shape of the `%{time_*}`
  values. `num_connects`, `proxy_used` and the `-v` lines still differ: BL-6124.
- `--connect-to` is applied by `UdpDatagramConnector` to the proxy open too; only a mapping
  that matches the proxy's own host and port (or a wildcard one) is affected. Left as is.
- Quality: 0 failing members for the Tftp and Engine libraries.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: e000de79 48cc034b d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. tftp through an unresolved SOCKS proxy exits 5 as curl does (ADR-1480)
