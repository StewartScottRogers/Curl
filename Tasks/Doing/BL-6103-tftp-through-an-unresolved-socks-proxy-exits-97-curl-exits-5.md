---
id: BL-6103
title: tftp through an unresolved SOCKS proxy exits 97; curl exits 5
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EndPointRecordingDatagramConnector.cs, Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitTests/TftpUnresolvedSocksProxyTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6103 — tftp through an unresolved SOCKS proxy exits 97; curl exits 5

## Goal

`tftp` through a SOCKS proxy whose name does not resolve ends as curl does.

## Context

Found while doing BL-6097 (2026-11-28, Windows). `curl -x socks5://nonexistent.invalid:1 tftp://127.0.0.1:1/x` exits 5 with real curl 8.22.0 and 97 with Curl, which also reports every `%{time_*}` as 0. The files in touches are a starting point: widen them to where the datagram proxy is chosen.

## Acceptance criteria

- [ ] The command above ends with real curl's exit code and stderr line.
- [ ] A focused unit test in the fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: e000de79 48cc034b d08bff81 3d836d5e.
