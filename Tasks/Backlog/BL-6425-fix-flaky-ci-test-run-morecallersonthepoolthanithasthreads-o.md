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
completed:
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

- [ ] The test no longer asserts a count of callers blocked at the same moment by a deadline.
- [ ] With the BL-6418 mutant applied by hand, the test fails; reverted, it passes. Recorded in the Log.
- [ ] 30 consecutive local runs pass while every CPU core is kept busy, for example with a parallel PowerShell busy loop.

## Notes

## Log

- 2026-12-05: Created.
