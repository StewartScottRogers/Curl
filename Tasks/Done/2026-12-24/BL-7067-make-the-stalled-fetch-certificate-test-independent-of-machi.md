---
id: BL-7067
title: Make the stalled-fetch certificate test independent of machine load
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/IntermediateOnlyProxyCacertTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/S3/S3ReferenceEndpointTests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-24
---
# BL-7067 — Make the stalled-fetch certificate test independent of machine load

## Goal

`VerifyPeer_StalledFetch_EndsWithinTheBudgetAsUnfetchable` passes however loaded the machine is.

## Context

During BL-6978 it took 31 s against its 20 s limit on a busy machine, then passed 3 of 3 alone. It measures wall-clock time; drive it with an injected `TimeProvider` instead. Narrow `touches` to the test's file.

## Acceptance criteria

- [x] The test asserts on injected time, still fails if the budget is ignored, and has no wall-clock limit.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (from BL-6979): `ServeAsync_CurlClosingBeforeTheRequestEnds_Throws` uses a real `-m 1` and also failed once under load. Treat it the same way.
- 2026-12-24, session lane 4. The test failed once more on a busy computer that day. It and `ForHandshake_StalledFetch_DoesNotOutlastTheConnectLimit`, written the same way, now run on `ManualTimeProvider`: the fetch moves the clock to one millisecond before its limit and then to the limit, and the test asserts it was cancelled at the second and not at the first.
- Shown, and not committed: with the fetch stalled 25 s of real time both pass; with the budget and the connect limit left out of the fetch's token both fail. The old test passed or failed by the clock alone: exit 60 also came from a fetch that was never cancelled.
- The S3 test of the note above needed no curl and no clock: it now hands the endpoint a connection that ends inside the request, and is named `ServeAsync_ClientClosingBeforeTheRequestEnds_Throws`.
- No library changed, so no gate did.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a84b2d2c c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51616771716 passed
