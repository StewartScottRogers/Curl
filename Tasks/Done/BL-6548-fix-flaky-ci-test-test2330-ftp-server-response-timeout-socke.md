---
id: BL-6548
title: Fix flaky CI test test2330 (FTP server response timeout, socket action API) on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches:
  - Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt
  - Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary
  - Transfer/Engine/Curl.Engine.UnitLibrary/TransferSocketWait.cs
  - Transfer/Engine/Curl.Engine.UnitLibrary/SocketActionGatedConnection.cs
  - Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs
  - Transfer/Engine/Curl.Engine.UnitTests/SocketActionGatedConnectionTests.cs
  - Transfer/Engine/Curl.Engine.UnitTests/ManagedMultiTransferTests.AwaitingData.cs
requirement: none
created: 2026-12-08
completed: 2026-12-10
---
# BL-6548 — Fix flaky CI test test2330 (FTP server response timeout, socket action API) on Windows

## Goal

Upstream case test2330 (FTP server response timeout with the socket action API) passes every time on Windows CI, exiting 28 as curl does, never 1.

## Context

test2330 is on `PassingUpstreamCases.txt`. It failed once on the identical tree `fb62732806`:
- Failed in pull_request run 48064697561, job `Build and test (windows-latest)`, on 2026-12-08 at 13:03 UTC.
- Passed in push run 48004280212 on the same commit, and in every earlier run.

The failure message: `test2330 is on PassingUpstreamCases.txt and now fails: <verify><errorcode>: expected exit code 28, got 1`, after 32 s (`UpstreamConformanceTests.UpstreamCase_RunThroughCurl_HoldsTheRatchet`).

Exit 1 is unsupported protocol, or a generic failure on the multi socket-action path. That means the timeout path sometimes ends through a different error, probably a race between the server-response timer and the socket-action loop under a loaded CI runner. The commit holds only task files, so the change did not cause this.

Start with upstream `tests/data/test2330` at curl 8.23.0 and the multi socket-action FTP timeout path in Curl.

## Acceptance criteria

- [x] The cause of the exit 1 is found and named in Notes, with the code path that returns 1 instead of 28.
- [x] test2330 exits 28 in 50 back-to-back local runs of the upstream case on Windows, under CPU load (for example, with a parallel `dotnet build` running).
- [x] A focused unit test in the fixed library's `.UnitTests` pins the timeout path to exit 28 (ADR-0482), using an injected `TimeProvider`, not wall-clock time.
- [x] `dotnet build -warnaserror` is clean and the fast tests of the changed projects pass.

## Notes

- Cause: the exit 1 is `cli_ev_download`'s own test limit, not a transfer result. `CliEvDownloadRun.WaitForCompletionAsync`
  writes `[t-0] transfer timed out` and returns 1 when `-m 3000` ms pass with no done message. Reproduced locally by
  running every FTP case at once with `DOTNET_PROCESSOR_COUNT=2` and `DOTNET_ThreadPool_ForceMaxWorkerThreads=4` (a
  starved pool, like a loaded 4-core CI runner): `[t-0] transfer timed out` after 3381 ms, and passing runs took 2354
  to 3053 ms where they should take about 1000 ms. Why it got that slow: once the FTP control read had passed its
  socket-action signal and waited for the server's delayed `USER` reply, `TransferSocketWait.Waiting` said
  `CurlPoll.None`. So `ManagedMultiTransfer.Settle` found the transfer unsettled and held the calling pool thread for
  the whole `SocketWaitSettleLimit` (200 ms, a synchronous `Task.WaitAny`) on every socket action. The timer callback
  then said 0, so the program came straight back for another 200 ms block, again and again. That busy, blocking loop
  starved the thread pool that the transfer's own continuations (sending `USER`, the server-response timer) run on.
  Under load those continuations ran seconds late, past the 3 s limit.
- Fix (Curl.Engine, outside the original `touches`, widened): `SocketActionGatedConnection.ReadAsync` marks a read the
  connection cannot answer at once as waiting for its data (`TransferSocketWait.BeginAwaitingData`/`EndAwaitingData`).
  While it waits, `Waiting` says `In` (as libcurl's transfer polls its socket for a reply), so a socket action finds the
  transfer settled at once and blocks nothing. It is not counted as an engine socket ready for a signal
  (`IsWaitingOnAnEngineSocket`), so `curl_multi_wait` does not spin on it. The timer callback is told the earliest
  deadline, or at most `SocketWaitSettleLimit` from now (`ManagedMultiTransfer.EarliestDeadlineOf`), so the application
  still comes back to collect an end that a protocol's own reply timer causes. After the fix the starved FTP runs end
  in 1014 to 1021 ms with timer callbacks of 200 rather than 0.
- Unit tests (ADR-0482): `ManagedMultiTransferTests.SocketActionAsync_ReadAwaitingDataEndedByItsReplyTimer_SettlesAtOnceAndFinishesWithOperationTimedOut`
  (on `TimerManualTimeProvider`: the action settles at once and the timer is told 2000, not 0, and the done message
  carries `OperationTimedOut`, 28), `..._ReadAwaitingDataWithAnEarlierDeadline_TellsTheDeadline`, and two
  `SocketActionGatedConnectionTests` cases. Both main tests fail with the fix taken out.
- Loop: test2330 run 50 times back to back (`CURL_UPSTREAM_CASE=2330`, the `Manual` test) under 24 CPU-burner processes
  with `DOTNET_PROCESSOR_COUNT=2` and `DOTNET_ThreadPool_ForceMaxWorkerThreads=4`: 50 of 50 exited 28 (each case took
  1598 to 4820 ms of wall time in the harness). Not dropped from `PassingUpstreamCases.txt`.
- Checks: `dotnet build Curl.slnx -warnaserror` clean; fast tests pass: Curl.Engine.UnitTests 3475, Curl.Conformance.UnitTests
  4530 (96 skipped), Libcurl.UnitTests 1592, Curl.Conformance.LibTest.UnitTests 1447.
  `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary`: 100% line, 100% branch, 0 failing members, worst CRAP 10.

## Log

- 2026-12-08: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: c1ee23f0 d6de1404 7b6f6d43 2beeba44.
- 2026-12-10: Doing -> Done. Settle no longer blocks on a read awaiting data; test2330 50/50 under load
