---
id: BL-6420
title: Fix CI failure Run_MoreCallersOnThePoolThanItHasThreads on macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6420 — Fix CI failure Run_MoreCallersOnThePoolThanItHasThreads on macOS

## Goal

The pool test and the unit4782 test pass on every platform on every run.

## Context

CI runs 47497571744 (13b8e6cf2a) and 47498195581 (9dc1b9ec02), macos-latest: "only 85 of 110 callers were blocked in the queue at once" after 30 s; first failing commit 76c1889ee1 (BL-6418). Also CI run 47496631930 (1ac5eb8f00), windows-latest: unit4782 scenario 0 "complete record delivered once" failed, the 200 ms close_notify bound expiring on a slow runner.

## Acceptance criteria

- [x] The pool test sizes its starved callers so a small runner passes, and still fails with a polling Thread.Sleep wait in WaitUntilRun.
- [x] The unit4782 scenarios that deliver a record no longer depend on the 200 ms bound.
- [x] 20 consecutive runs of the pool test pass.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: cf347183 be0b3c63 e55aafdf.
- 2026-12-05: Pool test: StarvedCallers 100 -> 16 and the all-blocked wait is 10 s (AllBlockedLimit). With the polling Thread.Sleep wait back in WaitUntilRun it failed ("only 42 of 48 callers were blocked in the queue at once"); reverted; 20 of 20 runs passed. unit4782 (run 47496631930): the 200 ms close_notify bound is timing-dependent for scenarios that deliver a record; those now get the 30 s bound (CloseNotifyTimeoutOf), the never-completing ones keep 200 ms. Curl.Conformance.UnitProgram.UnitLibrary: 0 failing members. macOS not run locally; the 16-caller margin is an estimate.
- 2026-12-05: Doing -> Done. pool test sized for small runners; unit4782 bound made generous where a record is delivered
