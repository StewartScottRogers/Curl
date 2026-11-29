---
id: BL-6135
title: tftp to a host that does not resolve reports num_connects 1 where curl reports 0 and prints no -v lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6124]
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpTransferEventsTests.cs, Curl.Engine.UnitTests/TftpUnresolvedHostTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6135 — tftp to a host that does not resolve reports num_connects 1 where curl reports 0 and prints no -v lines

## Goal

A `tftp` transfer to a host that does not resolve reports `%{num_connects}` and its `-v` lines as curl does.

## Context

Found while doing BL-6124. Measured on Windows with curl 8.22.0 (Schannel),
`curl -sS -v tftp://nonexistent.invalid/x -w 'nc=%{num_connects}'`: exit 6, `nc=0`, and the lines
`* Could not resolve host: nonexistent.invalid` twice, `* Could not resolve: nonexistent.invalid:69`
and `* closing connection #0`. Curl prints `nc=1` and none of those lines.
`ManagedEasyTransfer.CountsItsTftpSocket` leaves out only exit 5.

## Acceptance criteria

- [ ] The command above prints real curl's `num_connects`.
- [ ] The command above prints real curl's `-v` lines, the debug build's warning lines aside.
- [ ] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [ ] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 38931f69 38c2219b 30d6daac d08bff81 3d836d5e.
