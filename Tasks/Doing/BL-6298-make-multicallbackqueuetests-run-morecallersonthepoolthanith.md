---
id: BL-6298
title: Make MultiCallbackQueueTests Run_MoreCallersOnThePoolThanItHasThreads pass on a loaded machine without a wall-clock limit
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-03
completed:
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

- [ ] With the BL-6294 fix reverted locally, the rewritten test fails. With the fix in place, it passes. Notes record both runs.
- [ ] The test passes 10 runs in a row while another full `dotnet test` of a large project runs at the same time, to load the CPU. Notes record the loop.
- [ ] `dotnet build` is clean and `Curl.Engine.UnitTests` fast tests are green.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: e30b656b 6a0d05bc e57edc2d.
