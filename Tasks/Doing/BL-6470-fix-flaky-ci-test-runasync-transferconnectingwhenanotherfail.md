---
id: BL-6470
title: Fix flaky CI test RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects on Linux
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6470 — Fix flaky CI test RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects on Linux

## Goal

`Curl.Console.CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects` passes on every CI run, not only most: the cause of its one-off failure is found and removed (in the test or in the code it tests), without weakening what it checks.

## Context

Failed once in CI run 47582733671 (commit `ab64010cf6`, job `Build and test (ubuntu-latest)`) on `work/dark-factory`, then passed on the following runs, so it is flaky rather than broken: Failed in 30028 ms (arrange 1, act 0, assert 0): the test hit its 30 s limit. BL-6424 (commit f278648f6a) fixed a lost wakeup in the same -Z fail-early gate earlier; this is the same test class failing again once, between passing runs. Read the failure with `gh run view 47582733671 --log-failed`. Test project: `Hosts/Curl/Curl.Console.UnitTests`. Inject `TimeProvider` rather than widening a timeout; never `Thread.Sleep`.

## Acceptance criteria

- [ ] The cause of the one-off failure is named in Notes, with the evidence for it.
- [ ] The fix removes that cause; any timeout is not simply raised, and the test's assertions are not weakened.
- [ ] The test passes 50 times in a row locally (`dotnet test Hosts/Curl/Curl.Console.UnitTests --filter "FullyQualifiedName~RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects"` in a loop).
- [ ] `dotnet build -warnaserror` is clean and the fast tests of the changed projects are green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 78c4e56e 79919027 d90fb754 397163ad.
