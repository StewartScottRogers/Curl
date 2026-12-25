---
id: BL-7143
title: Stop a connect-limit timer that fires as its transfer ends from crashing the process
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapConnectPhaseLimit.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ConnectPhaseLimit.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpConnectPhaseLimit.cs, Hosts/Curl/Curl.Console/ParallelRun.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7143 — Stop a connect-limit timer that fires as its transfer ends from crashing the process

## Goal

A connect-limit or abort timer that fires while its transfer is ending can never end the process with an unhandled exception.

## Context

CI run 51308777797 (commit 4311bc8876, "Build and test (windows-latest)") lost its test host:
`ObjectDisposedException: The CancellationTokenSource has been disposed`, thrown by `source.Cancel()` in
`FtpConnectPhaseLimit.CancelOncePassed` (line 87) from a timer callback on the thread pool. `Dispose` disposes the timer and then the
source, but `ITimer.Dispose` does not wait for a callback already running, so the callback can cancel a disposed source. Nothing
catches an exception there, so `curl` itself would die the same way. The Conformance project then reported 3282 passed of about 4711 and no failed test;
a local run that stopped at 3246 on 2026-12-22 was probably the same crash.

The same unguarded pattern was read, not measured, in `FtpDataConnectLimit`, `ImapConnectPhaseLimit`, `Pop3ConnectPhaseLimit`,
`SmtpConnectPhaseLimit` and `ParallelRun` (the `--fail-early` abort timer). `MaxTimeWatchdog` and `LowSpeedWatchdog` guard
against it with a lock and a disposed check: follow them. The two FTP files are in BL-7052's `touches`, or beside them, and that task is in Doing in the same lane,
so the lane fixes them in the same commit and this task's `touches` leaves them out.

## Acceptance criteria

- [x] In all six types above, a timer callback that runs during or after `Dispose` cancels nothing and throws nothing, and a callback before it still cancels.
- [x] A unit test for each, in its library's own test project, fires the callback after `Dispose` through a fake `TimeProvider` (no sleeping) and failed before the fix.
- [x] Every other `CreateTimer` callback in production code was read for the same fault; the result is in Notes, and any other faulty one is fixed or filed.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

2026-12-23, session lane 5. Fixed all six types in one commit (the two FTP files too): a `disposed` flag under a
`System.Threading.Lock`, checked by the timer callback before it cancels and set by `Dispose` (in `ParallelRun`, by
`EndAsync`) before the source is disposed. The lock is held while cancelling: `Lock` is reentrant, so a continuation
run inline may dispose on the same thread, and `Dispose` holds it only to set the flag, so nothing waits on another
thread while holding it.

Each `*DisposalTests` and `ParallelRunAbortAfterEndTests` after-dispose test failed before the fix.

Every other production `CreateTimer` callback was read: `MaxTimeWatchdog`, `LowSpeedWatchdog` and
`HttpTransferDeadline` are guarded; `LibTestClock`'s callback has run before its event is disposed;
`TransferProgressRecorder` checks `finished`; `ParallelProgressMeter.DrawIfDue` and its `WriteGate` touch nothing
disposed; the WireGuard `TcpConnection` and `WireGuardPacketTunnel` callbacks start tasks whose exceptions stay in the
task. None can end the process.

2026-12-23 (coordinator): read the diff of 5233fd61b0 and ticked the first three criteria on the evidence above.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5795b26f ebbd430b ff36f40a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51324906187 passed on Windows, Linux and quality; macOS tests are skipped
