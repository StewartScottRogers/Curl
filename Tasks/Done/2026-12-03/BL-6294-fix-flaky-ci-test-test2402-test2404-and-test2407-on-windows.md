---
id: BL-6294
title: Fix flaky CI test test2402, test2404 and test2407 on Windows: HTTP/2 over HTTPS upstream cases hang past 20 seconds
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Engine.UnitLibrary/MultiCallbackQueue.cs, Curl.Engine.UnitTests/MultiCallbackQueueTests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6294 — Fix flaky CI test test2402, test2404 and test2407 on Windows: HTTP/2 over HTTPS upstream cases hang past 20 seconds

## Goal

Upstream cases test2402, test2404 and test2407 (HTTP/2 over HTTPS, several transfers) finish within the
ratchet's 20 seconds on every Windows CI run.

## Context

These cases fail on `windows-latest` in the fast tests with "test240x is on PassingUpstreamCases.txt
and now fails: curl did not finish within 20 seconds". The ratchet retries, so each failed case takes
about 80 seconds. They pass on Linux, on macOS, and on most Windows runs.

- CI run 47067440209, commit `6879ff2218` (2026-12-03): test2402 and test2404 failed.
- PR #455's run, 2026-12-02: test2402, test2404 and test2407 failed, and a rerun of the failed jobs passed.

A hang is the symptom, not a slow machine. Look at how Curl's HTTP/2 client ends several streams on one
TLS connection on Windows, for example:

- a final WINDOW_UPDATE or GOAWAY read that waits for bytes that never come;
- SslStream close_notify;
- the stand-in server's shutdown order.

Reproduce it locally with the manual runner in a loop:
`CURL_UPSTREAM_CASE=2402 dotnet test Curl.Conformance.UnitTests --filter "TestCategory=Manual"`, 30 or more
runs, and with `-v`/`--trace` in the case's command line if the harness allows. The fix may be in
`Curl.Http2.UnitLibrary`, `Curl.Networking.UnitLibrary` or the HTTP/2 stand-in in
`Curl.Conformance.UnitLibrary`. Refine `touches` once the cause is known.

## Acceptance criteria

- [x] Notes name the cause of the hang, with the evidence: the trace, or the stack of the stuck task.
- [x] Each of test2402, test2404 and test2407 passes 30 runs in a row through the manual runner on Windows.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the fix.
- [x] `dotnet build` is clean, and the fast tests are green for every test project the change can affect. `Measure-CodeQuality.ps1 -Library <each changed library>` shows 0 failing members.

## Notes

**Cause.** Not HTTP/2, TLS or the stand-in: thread-pool starvation from the multi interface's callback queue.
A multi-driven transfer runs on thread-pool threads, and every callback it asks for (each `-v` debug line,
header and write) is queued for the application's next `curl_multi_perform`; the transfer's thread blocks in
`MultiCallbackQueue.QueuedCallback.WaitUntilRun` until a perform has run it. That wait was a
`ManualResetEventSlim`, which the pool cannot see as blocking, and the libtest program's own perform loop
resumes on the pool too. Each run of lib2402 blocks a pool thread about 75 times (measured with temporary
instrumentation), so with several such cases and their abandoned first attempts at once on a four-core runner
(minimum 4 worker threads) the pool runs out of threads and adds one only through its starvation check, about one
a second under load. Cases 2402, 2404 and 2407 are the ratchet's verbose HTTP/2 multi programs (CURLOPT_PIPEWAIT,
four or two transfers, a debug callback per line), so they need the most round trips and stall first.

**Evidence.**
- CI timings show starvation, not a slow transfer: in run 47011398480 (PR #455) test2404's first attempt ended
  with "curl did not finish within 20 seconds" only after about 30 s and its second hit the 30 s case limit
  before the 20 s curl limit fired, so timer callbacks were 10 s late; in run 47067440209 the unlisted HTTP/3
  cases 2500 and 2501, normally 0.2 s, took 63 s and 53 s, past their own 30 s limit, and every case in flight
  finished in one burst at 08:55:33-38.
- A dump of a testhost running the ratchet rows test2* with the pool capped
  (`DOTNET_ThreadPool_ForceMaxWorkerThreads=3`, `DOTNET_PROCESSOR_COUNT=2`) stuck at test2402: of the three
  workers, two were HTTP/2 transfers blocked in `MultiCallbackQueue+QueuedCallback.WaitUntilRun` from
  `DebugCallbackTransferEvents.ReportResponseHeader` (`Http2StreamConnection.ReadAsync` ->
  `HttpResponseHeadReader.ReadStatusLineAsync`), the third the test platform's message loop, so no perform
  could run: a permanent deadlock with a capped pool, a stall for as long as injection takes without one.
- A console probe on 4 logical processors: 40 work items blocked on a `ManualResetEventSlim` got 11 threads
  in 20 s; blocked on a task they got all 40 in 5 s (the pool's cooperative-blocking compensation).
- The new unit test `Run_MoreCallersOnThePoolThanItHasThreads_ThePoolStartsThemAllSoonAndThePerformRunsEach`
  (48 callers here) took 16.7 s and 20.0 s against the old queue and 0.09-0.44 s with the fix.

**Fix.** `QueuedCallback` completes a `TaskCompletionSource` and its thread waits on that task
(`WaitAsync(token).GetAwaiter().GetResult()`), which the pool counts as a blocked thread and replaces at once;
continuations run synchronously so the waiter's wake-up needs no pool thread either.

**Not reproduced locally as a CI hang.** The cases never hung on this 24-thread machine: 30 manual runs each
before the fix, three loops at once (the only failures, one each for 2402 and 2407, were two loops writing the
same generated certificate file at once); two 25-run loops of the 240x/250x ratchet rows under
`DOTNET_PROCESSOR_COUNT=2`, 18 full Conformance suites three at a time and one whole-solution fast run pinned to
four cores all passed too, though
2402/2404/2407 took 1-4 s there against about 0.1 s for other cases. The stall was reproduced only with the pool
capped, as above.

**Verification.** With the fix, 30 sequential manual-runner runs each of 2402, 2404 and 2407: 90/90 passed.
Whole-solution `dotnet build`: 0 warnings, 0 errors. Fast tests of the whole solution: 114 test projects
passed, 60,044 tests, 0 failed (Curl.Engine.UnitTests alone: 3,374 passed, 7 skipped).
`Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary`: 0 failing members.

**Side finding, not fixed here.** `%APPDATA%\Microsoft\Crypto\Keys` on this machine holds about 156,000 key
files: the conformance harness's HTTPS stand-in loads its PKCS#12 certificates with persisted keys and never
deletes them. Worth its own task.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: f448d689 3d6b0c07 2f8b0ec3 0d3bbb7e.
- 2026-12-03: Doing -> Done. Multi callback waits now block on a task the thread pool compensates for; 2402/2404/2407 pass 30/30 each, fast tests green, Curl.Engine quality 0 failing.
