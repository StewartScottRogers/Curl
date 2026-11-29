---
id: BL-6135
title: tftp to a host that does not resolve reports num_connects 1 where curl reports 0 and prints no -v lines
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6124]
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpTransferEventsTests.cs, Curl.Engine.UnitTests/TftpUnresolvedHostTests.cs, Curl.Original.Protocol.Tftp.UnitLibrary/CLAUDE.md]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] The command above prints real curl's `num_connects`.
- [x] The command above prints real curl's `-v` lines, the debug build's warning lines aside.
- [x] A focused unit test in each fixed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The built `curl.exe` prints the four lines and `nc=0`, as real curl 8.22.0 does.
- Measured too: `tftp://abc.onion/x` notes the refusal once, then `Could not resolve: abc.onion:69`,
  `Could not resolve: abc.onion`, `closing connection #0`, and `nc=0`. `NameNotResolved` (was
  `SocksProxyNotResolved`) writes both shapes. No ADR: the behaviour is curl's, measured.
- `touches` gained the Tftp library's `CLAUDE.md`, which described the renamed method; no task in Doing names it.
- The `--connect-to` destination and second-URL `Negative DNS entry` variants need other projects: BL-6137.
- Full fast run: the only failure was this task's new Tftp test (it expected the wrong host); fixed, and the
  Tftp test project then passed 308 of 308. `Measure-CodeQuality.ps1` for the Engine and Tftp libraries:
  0 failing members.
- The tests are platform-neutral: fake connectors, no OS error text.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 38931f69 38c2219b 30d6daac d08bff81 3d836d5e.
- 2026-11-28: Doing -> Done. tftp to an unresolved host reports num_connects 0 and curl's -v lines
