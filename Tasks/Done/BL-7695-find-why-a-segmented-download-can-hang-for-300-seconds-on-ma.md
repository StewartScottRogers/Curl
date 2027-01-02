---
id: BL-7695
title: Find why a segmented download can hang for 300 seconds on macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7695 — Find why a segmented download can hang for 300 seconds on macOS

## Goal

A segmented download through Curl.Api ends with a result or an error; it cannot wait for ever.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe segments-download-a-file-in-parallel-ranges-in-csharp hangs 300 s on macOS and prints nothing (4 runs, last Surly CI run 52204266596); the .NET runtime itself was stuck.

## Acceptance criteria

- [x] The Notes say which code path could hang, or what was ruled out and how.
- [x] A unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

- Fix: commit "fix(api): BL-7695 run a transfer's callbacks where they are raised", ADR-2046. Changed
  `Hosts/Api` and `Transfer/Engine`.
- Path: `Curl.Api` drives transfers on one multi handle, so a transfer thread raising a callback (its progress
  callback is always set) blocked a thread pool thread until the driver loop, which needs a pool thread, ran it,
  some while holding `CallbackTransferProgress`'s lock. `--segments` runs several such transfers at once.
  With 3 processors on a 100% loaded Windows machine one hop waited up to 4.5 s.
- Not proven: that this is Surly's 300 s hang. No permanent deadlock was found by reading, and the stalls seen
  here all ended. The loaded machine also stalled where Curl queues no callback (31 s in
  `SurlServer.StartAsync`; 46 s in `CurlClient.Create` after the fix), so before and after times prove nothing.
- Ruled out by reading: a lost wake-up in `MultiTransferDriver` (each wait lasts at most 1 s) and in
  `ResponseBodyBuffer`.
- Surly's log: the `sample` output in run 52435379038 is cut by `verify.py`'s `STUCK_MAX` (4000 characters)
  and shows only one process, the `dotnet run` host, so the program's own stacks were never seen.
- Test seen failing without the fix (30 s timeout):
  `PerformAsync_CallbacksRunWhereRaised_WriteFromAnotherThreadWaitsForNoFurtherPerform`.
- GitHub check run 53116655457: Windows and Linux jobs and all four quality gates passed; the two macOS jobs
  still queued were cancelled at the coordinator's instruction.

Stopped 2027-01-01 at the factory's close. Its work is on master and tagged v1.0.3. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 789ff1f8 b37c5107.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
