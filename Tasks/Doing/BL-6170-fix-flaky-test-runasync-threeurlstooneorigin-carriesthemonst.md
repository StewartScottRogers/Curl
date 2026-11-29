---
id: BL-6170
title: Fix flaky test RunAsync_ThreeUrlsToOneOrigin_CarriesThemOnStreamsOneThreeAndFiveOfOneConnection
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console.UnitTests/CurlCommandRunnerHttp2MultiplexingTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6170 — Fix flaky test RunAsync_ThreeUrlsToOneOrigin_CarriesThemOnStreamsOneThreeAndFiveOfOneConnection

## Goal

The test passes however the machine schedules it.

## Context

On 2026-11-29 (BL-6162, lane 2, other lanes building) it failed after 1 minute in one
`dotnet test Curl.Console.UnitTests` run, having passed in the solution's fast tests just before;
alone it passes in under a second.

## Acceptance criteria

- [ ] The cause of the failure is named under Notes.
- [ ] The test waits for every event it needs rather than relying on timing or scheduling order.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 63cc3328 66dafef6 3d836d5e.
