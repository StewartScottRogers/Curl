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
completed:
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

- [ ] The Log states the cause, with evidence: a race in the product code, or the test's timing.
- [ ] 30 consecutive local runs of the test pass, along with the BL-6401 retry test.
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Console` reports 0 failing members if production code changed.

## Notes

## Log

- 2026-12-05: Created.
