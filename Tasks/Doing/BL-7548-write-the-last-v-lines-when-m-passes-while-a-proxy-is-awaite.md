---
id: BL-7548
title: Write the last -v lines when -m passes while a proxy is awaited
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectTimeout.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7548 — Write the last -v lines when -m passes while a proxy is awaited

## Goal

`-v -m N` through a proxy that never answers the CONNECT always ends with `* Connection timed out after N milliseconds` and `* closing connection #N`, as curl 8.24.0's does.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7546, with a loopback listener that accepts and never answers.

- `-v -m 1 -x http://<listener> scp://127.0.0.1:1/x` on Linux: Curl left both lines out in one run; its error line said 1022 milliseconds. The same command with `sftp`, and both on Windows, showed the lines.
- Two timers watch `-m`: the connector's own limit, which reports the lines, and the run's watchdog, which cancels the transfer's token. Probably the watchdog fired first; a test has to show it. If so, every protocol that connects through the connector is affected.

## Acceptance criteria

- [ ] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac d85d3d1d c271975f.
