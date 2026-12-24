---
id: BL-7067
title: Make the stalled-fetch certificate test independent of machine load
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-22
completed:
---
# BL-7067 — Make the stalled-fetch certificate test independent of machine load

## Goal

`VerifyPeer_StalledFetch_EndsWithinTheBudgetAsUnfetchable` passes however loaded the machine is.

## Context

During BL-6978 it took 31 s against its 20 s limit on a busy machine, then passed 3 of 3 alone. It measures wall-clock time; drive it with an injected `TimeProvider` instead. Narrow `touches` to the test's file.

## Acceptance criteria

- [ ] The test asserts on injected time, still fails if the budget is ignored, and has no wall-clock limit.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (from BL-6979): `ServeAsync_CurlClosingBeforeTheRequestEnds_Throws` uses a real `-m 1` and also failed once under load. Treat it the same way.

## Log

- 2026-12-22: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a84b2d2c c271975f efc6e1b7.
