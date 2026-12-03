---
id: BL-6298
title: Make MultiCallbackQueueTests Run_MoreCallersOnThePoolThanItHasThreads pass on a loaded machine without a wall-clock limit
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitTests/MultiCallbackQueueTests.cs, Curl.Engine.UnitTests/Curl.Engine.UnitTests.csproj]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6298 — Make MultiCallbackQueueTests Run_MoreCallersOnThePoolThanItHasThreads pass on a loaded machine without a wall-clock limit

## Goal

`Run_MoreCallersOnThePoolThanItHasThreads_ThePoolStartsThemAllSoonAndThePerformRunsEach` in
`Curl.Engine.UnitTests/MultiCallbackQueueTests.cs` still fails against the code before BL-6294, and
passes on a machine at full CPU load.

## Context

BL-6294 (commit `09bb5453d0`) fixed a thread-pool starvation hang. `MultiCallbackQueue.QueuedCallback`
now waits on a task, not a `ManualResetEventSlim`, so the pool counts the wait as blocking. The new
test checks this with a wall-clock limit: callerCount callers have to finish within
`StarvedCallersLimit` = 6 s.

On 2026-12-03, with six lanes building and testing on the same machine, BL-6296's lane saw the test
time out after a rebase and fail on every rerun. A wall-clock limit is load-dependent, and CI runners
can be slow too.

Find a check that doesn't depend on load. One option is to count the pool's thread injections, or
compare `ThreadPool.ThreadCount` growth, against a control that blocks on `ManualResetEventSlim`.
Another is to have the callers block on a gate the test opens only once all of them have started,
and assert they all started. That second one fails with the old wait no matter how fast the machine
is, because the pool never sees the old wait as blocking. Keep the test a unit test. If it truly
needs wall-clock time, move it to `LongRunning` (CLAUDE.md, ADR-0421). Do not delete it.

## Acceptance criteria

- [x] With the BL-6294 fix reverted locally, the rewritten test fails. With the fix in place, it passes. Notes record both runs.
- [x] The test passes 10 runs in a row while another full `dotnet test` of a large project runs at the same time, to load the CPU. Notes record the loop.
- [x] `dotnet build` is clean and `Curl.Engine.UnitTests` fast tests are green.

## Notes

**Why it failed on 2026-12-03: memory, not CPU.** The machine was at 95-98% memory load (six lanes). The .NET thread
pool adds threads for a wait it sees as blocking (cooperative blocking) only while the GC's `MemoryLoadBytes` is
below `HighMemoryLoadThresholdBytes`. Above that, a task wait gets no more help than a `ManualResetEventSlim` wait,
and threads come only from the starvation check. A console probe at 97% load showed it: 48 callers blocked on a task
got only starvation adjustments (reason 6) and 44/48 started in 30 s. With the AppContext switch
`System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage` set, the same probe got cooperative-blocking adjustments
(reason 8) and 48/48 started in 0.02 s. (The `DOTNET_ThreadPool_Blocking_IgnoreMemoryUsage` environment variable had
no effect.) The test's diagnostic run inside testhost gave the same picture: only reason 6, 17 steps over about
21 s.

**New check.** `Run_MoreCallersOnThePoolThanItHasThreads_ThePoolAddsThreadsBecauseItSeesThemBlockedAndThePerformRunsEach`
listens in-process, with an `EventListener` on `Microsoft-Windows-DotNETRuntime` (Threading keyword), to
`ThreadPoolWorkerThreadAdjustmentAdjustment`. It asserts that the pool made at least one adjustment with reason
`CooperativeBlocking` (8): the reason names how the threads were added, not how fast. Under any CPU load, only the
fixed wait produces it; the old `ManualResetEventSlim` wait only ever gets reason `Starvation` (6). The callers are
gated: the perform starts only once all callerCount callers are blocked in the queue together. The test then asserts
that each one ran. The 30 s `Limit` stays only as a hang guard. `Curl.Engine.UnitTests.csproj` sets
`System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage=true` (RuntimeHostConfigurationOption) so the pool's
cooperative blocking works in this test process at any memory load. `touches` widened to the csproj.

**Revert / fix.** With 09bb5453d0's change to `MultiCallbackQueue.cs` reverted locally (`git apply -R`, never
committed): 2 runs, both failed on the CooperativeBlocking assertion (42 s and 48 s). With the fix: passed (115 ms,
178 ms).

**Loaded loop.** Three back-to-back `dotnet test Curl.Conformance.UnitTests --filter "TestCategory!=Integration"`
runs (4,473 passed each) ran from 07:40:52 to 07:44:04 (Arizona). The 10 test runs ran inside that window,
07:41:13-07:43:31, and passed 10/10 (114 ms to 5 s each). A first 10-run loop beside one Conformance run had also
passed 10/10.

**Verification.** Whole-solution `dotnet build Curl.slnx`: 0 warnings, 0 errors. `Curl.Engine.UnitTests` fast tests:
3,408 passed, 7 skipped, 0 failed. No product code changed, so no quality measurement was needed.

**Side finding.** The product fix (BL-6294) gets no compensation either when the machine is above the GC's
high-memory load. A multi-driven transfer can then still stall on the starvation check. Curl.Console could set the
same switch in its runtimeconfig; Libcurl hosts are not ours to configure. Not changed here.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e30b656b 6a0d05bc e57edc2d.
- 2026-12-03: Doing -> Done. MultiCallbackQueue thread-pool test asserts the pool's CooperativeBlocking adjustment instead of a wall-clock limit; fails with the BL-6294 fix reverted, passes 10/10 under load
