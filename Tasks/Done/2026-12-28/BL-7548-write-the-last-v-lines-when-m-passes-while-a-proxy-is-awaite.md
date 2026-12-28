---
id: BL-7548
title: Write the last -v lines when -m passes while a proxy is awaited
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs, Transfer/Core/Curl.Core.UnitTests/MaxTimeWatchdogFailureOfTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/Internals.md, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.cs, Transfer/Engine/Curl.Engine.UnitTests/TransferPerformerTests.MaxTimeDuringConnect.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7548 — Write the last -v lines when -m passes while a proxy is awaited

## Goal

`-v -m N` through a proxy that never answers the CONNECT always ends with `* Connection timed out after N milliseconds` and `* closing connection #N`, as curl 8.24.0's does.

## Context

Found by session lane 6 on 2026-12-28 while measuring BL-7546, with a loopback listener that accepts and never answers.

- `-v -m 1 -x http://<listener> scp://127.0.0.1:1/x` on Linux: Curl left both lines out in one run; its error line said 1022 milliseconds. The same command with `sftp`, and both on Windows, showed the lines.
- Two timers watch `-m`: the connector's own limit, which reports the lines, and the run's watchdog, which cancels the transfer's token. Probably the watchdog fired first; a test has to show it. If so, every protocol that connects through the connector is affected.

## Acceptance criteria

- [x] Each case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 285e6fba83, session lane 6, 2026-12-28.
- Cause, proved with a fake clock: two timers that start at different times. The connector counts `-m` from the connect's start, the run's watchdog from the transfer's. The connector takes the watchdog's cancellation for its own limit only in its last quarter, at most 500 ms. A transfer that spends longer than that before its connect lost both lines every time; at `-m 1` that is a start of over 250 ms.
- Measured before the fix through a silent proxy, runs that lost both lines: `scp -m 1` 0 of 60 on Linux and 0 of 60 on Windows; `scp -m 0.4` 5 of 20 on Linux and 1 of 20 on Windows. `sftp`, `gopher`, `imap`, `pop3`, `smtp`, `ftp`, `telnet`, `rtsp`, `ldap` and `mqtt` lost them too, 1 to 4 of 20 at `-m 0.2` or `-m 0.4`. `dict`, `ws`, `http`, `https` and `tftp` did not in these runs; `http` reports such a connect itself. The loops were stopped before their last cases.
- Fix: `TransferPerformer` writes the two lines when the watchdog ended a connect that nobody reported, for every scheme. A name still being resolved then gives `Resolving timed out after N milliseconds`, as the connector does.
- Measured after it, the same loops without `smb`: none lost in 700 runs on Linux, all cases, and none in at least 580 on Windows, stopped after `rtsp -m 0.4`. JIT builds.
- Tests: `TransferPerformerTests.MaxTimeDuringConnect.cs` pins the connector first, both at once, the watchdog just before and the watchdog long before; the last failed before the fix.
- Not the same race: `ExecuteAsync_HandshakeOutlastsTheLimit_...` red in run 52342008795 has no `-m`; filed as BL-7551.
- Difference left, not filed: `smb` writes no `closing connection` line for any failed connect, a refused one included. The Windows reference build has no `smb`, so what curl writes was not measured.
- GitHub check 52347211771: every job that ran passed, on this commit's tree before a last rebase that brought only WireGuard and task files. macOS is left out of the checks for now. Measured gates: no member this change touched is outside them.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 53d2beac d85d3d1d c271975f.
- 2026-12-28: Doing -> Done. CI run 52351539555 passed
