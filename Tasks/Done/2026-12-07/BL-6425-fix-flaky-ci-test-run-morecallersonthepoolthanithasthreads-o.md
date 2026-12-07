---
id: BL-6425
title: Fix flaky CI test Run_MoreCallersOnThePoolThanItHasThreads on macOS without a blocked-count deadline
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6425 — Fix flaky CI test Run_MoreCallersOnThePoolThanItHasThreads on macOS without a blocked-count deadline

## Goal

`Run_MoreCallersOnThePoolThanItHasThreads_ThePoolAddsThreadsBecauseItSeesThemBlockedAndThePerformRunsEach` passes on every CI run on Windows, Linux and macOS.

## Context

This is the third fix for this test:
- BL-6418 (76c1889ee1) replaced the CooperativeBlocking event check with an "all N callers blocked at once" check. With 100 callers, that failed on macOS every time.
- BL-6420 (801d73c889) cut it to 16 callers with a 10 s deadline. It still failed once on macos-latest in the CI run for f278648f6a (2026-12-05 ~04:50 Arizona) after 10 s, between green runs.

The 3-core hosted macOS runner, under the whole fast suite, does not reliably grow its pool to block N callers at once within a deadline. Any assertion that "the pool reaches N concurrent blocked callers by time T" depends on the runtime's thread-injection rate, so it stays flaky.

What the test must still prove: MultiCallbackQueue blocks its callers in a way the pool can see (BL-6294), so callers waiting in the queue never starve the perform. Assert progress, not concurrency. For example:
- Start more callers than `ThreadPool.GetMinThreads` gives at once.
- Assert that every perform runs and every caller returns, within a generous bound such as 60 s.
- Assert that the mutant (a polling `Thread.Sleep` wait in `WaitUntilRun`, the BL-6418 mutant) deadlocks or stays far slower. Use a bound the correct code meets by a wide margin and the mutant cannot.

Alternatively, raise `ThreadPool.SetMinThreads` for the test (restored in cleanup), so blocking needs no injection, and keep a separate check that the wait is pool-visible. Decide which, and record why in the Log.

## Acceptance criteria

- [x] The test no longer asserts a count of callers blocked at the same moment by a deadline.
- [x] With the BL-6418 mutant applied by hand, the test fails; reverted, it passes. Recorded in the Log.
- [x] 30 consecutive local runs pass while every CPU core is kept busy, for example with a parallel PowerShell busy loop.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 6099ed53 72ac3142 95c0b347.
- 2026-12-05: Design: split the test in two, no injection-rate dependence. (1) Run_CallerOnAThreadPoolThread_WaitsInAWaitThePoolCountsAsBlocked reads the runtime's own blocked-thread count (PortableThreadPool._numBlockedThreads, by reflection; a missing field fails the test) and asserts a pool caller waiting in the queue raises it within 10 s - the pool counts a visible wait at once, before blocking, so this is deterministic. (2) Run_MoreCallersOnThePoolThanItHasThreads_ThePerformQueuedBehindThemRunsEachAndEveryCallerReturns queues the perform as a pool item behind min/ThreadCount + 16 callers and asserts progress (every caller returns its answer) within 60 s. Rejected: a pure progress bound with 200 starved callers (plus ThreadsToAddWithoutDelay_ProcCountFactor=100): the correct code took 12-43 s under a full busy loop, too close to the mutant's 100 s floor; and SetMinThreads, which still needs a separate visibility check. Mutant (polling Thread.Sleep(1) wait in WaitUntilRun): (1) failed "the caller's wait ... the thread pool does not count as blocked" after 10 s; reverted, both pass. 30/30 runs with every core busy (blocked check max 785 ms, progress max 3 s) and 30/30 with DOTNET_PROCESSOR_COUNT=3 and every core busy (max 933 ms, progress max 7 s). No production change.
- 2026-12-05: Doing -> Done. test split: deterministic pool blocked-count check plus a 60 s progress check; mutant caught; 60/60 runs under full CPU load
