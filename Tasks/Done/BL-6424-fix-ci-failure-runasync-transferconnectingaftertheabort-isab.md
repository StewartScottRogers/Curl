---
id: BL-6424
title: Fix CI failure RunAsync_TransferConnectingAfterTheAbort_IsAbortedOnceConnected on Linux
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs, Hosts/Curl/Curl.Console/ParallelHostSlot.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6424 — Fix CI failure RunAsync_TransferConnectingAfterTheAbort_IsAbortedOnceConnected on Linux

## Goal

`Curl.Console.CurlCommandRunnerParallelFailEarlyAbortTimingTests.RunAsync_TransferConnectingAfterTheAbort_IsAbortedOnceConnected` passes on Windows, Linux and macOS.

## Context

CI run for 2f7c6ed5a5 (`work/dark-factory`, 2026-12-05 ~03:39 Arizona), ubuntu-latest, Fast tests: the test threw `TimeoutException: The operation has timed out.` at `CurlCommandRunnerParallelFailEarlyAbortTimingTests.cs:134` after 30 s. Windows and macOS passed in the same run. It has not failed before this run.

Suspect first: BL-6401 (c2e3906745, fitness STD-295) changed `-Z` scheduling. A transfer waiting for a `--retry` now gives up its per-host place (`ParallelHostSlot.cs`) and takes it again before the next attempt. That change landed shortly before this run. BL-6167 (9cfe5fed37) set the behaviour this test pins: a connecting `-Z --fail-early` transfer ends by itself once connected. Check whether the slot release or re-acquire can leave the connecting transfer waiting on a place after the abort, and whether the test's own wait depends on timing.

Steps:
1. Run the test 30 times on Windows with BL-6401 and with it reverted locally. Don't push the revert.
2. Read the code path for a release/re-acquire race.
3. Fix the product code if it can hang, or make the test deterministic if only the test is timing-dependent.

## Acceptance criteria

- [x] The Log states the cause, with evidence: a race in the product code, or the test's timing.
- [x] 30 consecutive local runs of the test pass, along with the BL-6401 retry test.
- [x] `Measure-CodeQuality.ps1 -Library Curl.Console` reports 0 failing members if production code changed.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: a06f218e 1a7f1f95 63fc3c23.
- 2026-12-05: Cause: a lost wake-up in the product, `ParallelTransferMulti.PerformAsync`, not BL-6401. The CI stack fails at line 134, `WhenStartedAsync("/2")`: transfer 2 never reached its handler; no retry is involved, so `ParallelHostSlot` never gave a place up. `PerformAsync` called `multi.Wakeup()` before `gate.WaitAsync()`. When the runner's thread paused between the two, the loop could take that wakeup, run a turn, release the gate, take it again and poll again before the attempt queued for the gate. The attempt then waited out the whole poll. In the product that is up to 1 s (`PollTimeoutMilliseconds`) before a `-Z` transfer starts. In the test the multi handle's poll runs on the `ManualTimerTimeProvider`, which never advances, so the wait is forever and the test times out after 30 s. Evidence: the new deterministic `ParallelTransferMultiTests.PerformAsync_LoopTakesTheWakeupBeforeTheAttemptWaitsForTheGate_TheAttemptStillGetsIn` runs the loop's whole turn inline in the second attempt's `Wakeup` call. Against the old code it fails after 10 s with the second transfer never started; with the fix it passes in milliseconds.
- 2026-12-05: Fix: `PerformAsync` now queues for the gate first (`Task enteredGate = gate.WaitAsync()`), then wakes the loop, then awaits the gate. A wakeup the loop takes now always ends with the gate handed to the queued attempt. Verified: 30 consecutive runs of the CI test, the BL-6401 test class `ParallelRetryWaitDoesNotBlockOthersTests` and `ParallelTransferMultiTests`, under a busy loop on every core: 30 passed, 0 failed. The changed files are `Hosts/Curl/Curl.Console/ParallelTransferMulti.cs` and `Hosts/Curl/Curl.Console.UnitTests/ParallelTransferMultiTests.cs`, not the files named in `touches`.
- 2026-12-05: Doing -> Done. Lost wake-up in ParallelTransferMulti.PerformAsync fixed: queue for the gate before waking the loop; deterministic test added; 30/30 runs under CPU load; quality 0 failing.
