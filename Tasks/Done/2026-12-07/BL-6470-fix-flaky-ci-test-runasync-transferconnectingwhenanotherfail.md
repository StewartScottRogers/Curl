---
id: BL-6470
title: Fix flaky CI test RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects on Linux
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6470 — Fix flaky CI test RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects on Linux

## Goal

`Curl.Console.CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects` passes on every CI run, not only most: the cause of its one-off failure is found and removed (in the test or in the code it tests), without weakening what it checks.

## Context

Failed once in CI run 47582733671 (commit `ab64010cf6`, job `Build and test (ubuntu-latest)`) on `work/dark-factory`, then passed on the following runs, so it is flaky rather than broken: Failed in 30028 ms (arrange 1, act 0, assert 0): the test hit its 30 s limit. BL-6424 (commit f278648f6a) fixed a lost wakeup in the same -Z fail-early gate earlier; this is the same test class failing again once, between passing runs. Read the failure with `gh run view 47582733671 --log-failed`. Test project: `Hosts/Curl/Curl.Console.UnitTests`. Inject `TimeProvider` rather than widening a timeout; never `Thread.Sleep`.

## Acceptance criteria

- [x] The cause of the one-off failure is named in Notes, with the evidence for it.
- [x] The fix removes that cause; any timeout is not simply raised, and the test's assertions are not weakened.
- [x] The test passes 50 times in a row locally (`dotnet test Hosts/Curl/Curl.Console.UnitTests --filter "FullyQualifiedName~RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects"` in a loop).
- [x] `dotnet build -warnaserror` is clean and the fast tests of the changed projects are green.
## Notes

- Cause: the tests' manual clock, `Hosts/Curl/Curl.Console.UnitTests/ManualTimerTimeProvider.cs`, kept its timers in a plain `List<T>` with no lock, while the -Z run creates timers on it from two threads at the same moment. When transfer /1 ends, the managed multi loop hands its result over and polls again at once, creating its poll delay on the clock (`ManagedMultiTransfer.Waiting.cs`, `Task.Delay(..., timeProvider, ...)`). On another thread, the attempt's continuation records the end and starts the `--fail-early` abort delay (`ParallelRun.FailEarly`, `CreateTimer`). Two `List.Add` calls at once can lose one entry, or throw while the list grows. If the abort timer is lost, `clock.Advance(1000)` never fires it, transfer /3 is never aborted, and `await run` times out at 30 s.
- Evidence: the CI failure is at line 68 (`int exitCode = await run;`), after `n=1 e=42` was written and the clock advanced. So the earlier waits passed, and only the abort delay's timer failed to fire. `RecordEnd` (which creates the timer) runs before /1's report is written, and the test waits for that report through `TextWaitingStream`'s lock. So the timer was created before `Advance` in program order, and a late creation is ruled out. The new `ManualTimerTimeProviderTests.Advance_TimersCreatedOnManyThreadsAtOnce_FiresEveryOne` fails on the old clock (`Parallel.For` creating 20,000 timers threw inside `List.Add`) and passes on the new one.
- Fix: the clock keeps its timers, its time and each timer's due time under one `Lock`, and fires callbacks outside it, as Curl.Quic.UnitTests' clock already did. No production code changed. No timeout and no assertion of the test changed.
- Measured: target test 50 of 50 passes in a loop; Curl.Console.UnitTests fast tests 3691 passed, 43 skipped; full `dotnet build -m:4` clean (warnings are errors). Not verified: a Linux run (lanes test on Windows only). The race is in thread-unsafe list code, so it is platform-neutral, and Linux's scheduling on a 2-core runner only made it likelier.
- `touches` named only the test file; the fix is in the test project's clock beside it and in a new test file for the clock.
## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 78c4e56e 79919027 d90fb754 397163ad.
- 2026-12-05: Doing -> Done. Tests' manual clock lost timers created on two threads at once; it now keeps them under a lock
