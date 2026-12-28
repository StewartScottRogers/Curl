---
id: BL-7355
title: Name the local address and port in the -v line of a refused connect on Linux
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7355 — Name the local address and port in the -v line of a refused connect on Linux

## Goal

On Linux, the -v line of a refused connect names the local address and port curl names.

## Context

Measured in WSL, 2026-12-24 (session lane 5): curl 8.21.0 writes `connect to 127.0.0.1 port P from 127.0.0.1 port 59884 failed: Connection refused`; a linux-x64 build of Curl writes `from 0.0.0.0 port 0`. On Windows both write `from 0.0.0.0 port N`. Not measured with 8.24.0 on Linux.

## Acceptance criteria

- [x] A refused loopback connect on Linux gives the local address and port in the line.
- [x] A focused unit test pins it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Cause, measured with a linux-x64 probe (2026-12-26): .NET gives no `LocalEndPoint` for a socket whose connect failed
unless it was bound first. `TcpDialer.BindToAnyPortOffWindows` now binds any address and port 0 before the connect,
off Windows (ADR-1985). The built linux-x64 Curl in WSL writes `from 127.0.0.1 port 39239` and `from ::1 port 37825`; curl 8.24.0 on Linux writes the same line, `from 127.0.0.1 port 41948`.
The unit test's refused-connect case runs on Windows and Linux; macOS was not measured. Gates: Networking 100/100, 0
failing members; the consumer suites passed.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 7881dbe1 c1c60e77 c271975f.
- 2026-12-26: Doing -> Done. CI run 52054087591 passed
