---
id: BL-6418
title: Fix flaky CI test Run_MoreCallersOnThePoolThanItHasThreads on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6418 — Fix flaky CI test Run_MoreCallersOnThePoolThanItHasThreads on Windows

## Goal

`Curl.Engine.MultiCallbackQueueTests.Run_MoreCallersOnThePoolThanItHasThreads_ThePoolAddsThreadsBecauseItSeesThemBlockedAndThePerformRunsEach` passes on every CI run, on every platform.

## Context

CI run 47488757758 (commit 60178437ba, `work/dark-factory`, 2026-12-04 23:33 Arizona) failed this test on windows-latest only, after 30 s:
`Assert.IsTrue(SpinWait.SpinUntil(() => adjustments.CooperativeBlockingAdjustments > 0, Limit))`: no `ThreadPoolWorkerThreadAdjustmentAdjustment` event with reason CooperativeBlocking arrived within the limit. The runs before and after it (fe14e1abdb, 528508a212, d754f7a298) passed, so it is flaky, not broken.

BL-6298 (28b8227d47) already replaced a wall-clock limit with this event check, because at high memory load the pool turns cooperative blocking off. The event-based check still depends on the runtime choosing to inject a thread for that reason within 30 s. On a loaded hosted runner it may grow the pool by starvation (hill-climbing) instead, or not at all, since the pool can already have enough threads. The behaviour under test is that every caller's perform runs while more callers block than the pool has threads. Assert that outcome, with a deterministic setup such as `ThreadPool.SetMinThreads` restored in cleanup, or by bounding the callers to the pool's current thread count plus one. Don't assert which runtime heuristic added the thread.

## Acceptance criteria

- [x] The test asserts that every perform ran, and no longer requires a CooperativeBlocking adjustment event.
- [x] The test still fails if `MultiCallbackQueue` blocks pool threads in a way the pool cannot see (re-introduce the BL-6294 bug by hand, see it fail, revert; record it in the Log).
- [x] 20 consecutive local runs of the test pass (`dotnet test Transfer/Engine/Curl.Engine.UnitTests --filter "FullyQualifiedName~Run_MoreCallersOnThePoolThanItHasThreads"`).

## Notes

## Log

- 2026-12-05: Removed the CooperativeBlocking event listener and its assertion; the test asserts all 132 callers blocked at once within 30 s (StarvedCallers raised 16 to 100 so a starvation-only pool cannot make it) and every perform ran. Re-introduced the BL-6294 bug by hand (Thread.Sleep polling wait in WaitUntilRun): failed "only 59 of 132 callers were blocked in the queue at once"; reverted. 20 consecutive runs passed.

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 6acd285d 4454ced1 736aef31.
- 2026-12-05: Doing -> Done. Test asserts the outcome (all callers blocked, every perform ran), not the pool heuristic
