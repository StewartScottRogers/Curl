---
id: BL-6140
title: tftp -v lines for an unresolved --connect-to destination or an already unresolved host differ from curl
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6135]
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Curl.Original.Protocol.Tftp.UnitLibrary/CLAUDE.md, Curl.Original.Protocol.Tftp.UnitTests/TftpTransferEventsTests.cs, Curl.Protocol.Abstractions.UnitLibrary/DatagramOpenResult.cs, Curl.Protocol.Abstractions.UnitTests/DatagramOpenResultTests.cs, Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Curl.Networking.UnitTests/UdpDatagramConnectorTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6140 — tftp -v lines for an unresolved --connect-to destination or an already unresolved host differ from curl

## Goal

A `tftp` transfer whose `--connect-to` destination, or whose already unresolved host, does not resolve prints curl's `-v` lines.

## Context

Found while doing BL-6135, which reports `TftpTransferEvents.NameNotResolved` with the URL's host and port.
Measured on Windows with curl 8.22.0 (Schannel):

- `curl -sS -v tftp://a.invalid/x --connect-to a.invalid:69:b.invalid:70`: `Could not resolve host: b.invalid` twice,
  `Could not resolve: b.invalid:70`, `closing connection #0`. Curl names `a.invalid:69` in the third line, because
  `DatagramOpenResult` does not carry the destination `UdpDatagramConnector` mapped to.
- `curl -sS -v tftp://nonexistent.invalid/a tftp://nonexistent.invalid/b`: the second transfer prints
  `Negative DNS entry`, `Could not resolve host: nonexistent.invalid`, `Could not resolve: nonexistent.invalid:69`,
  `Could not resolve: nonexistent.invalid`, `closing connection #1`. Curl repeats the first transfer's lines.
  The TCP connector's negative cache is in `Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs`.

## Acceptance criteria

- [x] Both command lines above print real curl's `-v` lines, the debug build's warning lines aside.
- [x] A focused unit test in each changed library's `.UnitTests` project pins the behaviour (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Both command lines diffed against curl 8.22.0 (ucrt64, the reference build): identical.
- The Context's second measurement does not hold on that build: the second transfer repeats the first's
  lines, which Curl already printed. `Negative DNS entry` starts with the third transfer to a host and
  port (mingw64 8.21.0 starts it with the second). `UdpDatagramConnector` now does the third-on case,
  also identical to curl for four ports/case mixes, a SOCKS proxy and `--connect-to` (ADR-1505).
- `TcpConnector` has the same third-transfer gap: filed as BL-6153.
- Quality: the whole `-Library` run hit a 45-minute limit (it reaches nearly every test project), so
  coverage was collected from the three direct test projects and scored with `-SkipTestRun`. It found
  `OpenAsync` at complexity 12; fixed by extracting `FailureWithoutLookUp`, and Networking rescored
  clean for it. The rows left are untouched members that other test projects cover.
- Fast tests: the whole run passed before that extraction; after it the solution built clean and
  `Curl.Networking.UnitTests` passed again.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9711d93e 29d36d66 d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. tftp -v lines name an unresolved --connect-to destination, and the third transfer on to an unresolved host says Negative DNS entry
