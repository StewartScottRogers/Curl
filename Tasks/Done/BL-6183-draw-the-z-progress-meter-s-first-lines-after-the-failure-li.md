---
id: BL-6183
title: Draw the -Z progress meter's first lines after the failure lines of transfers that fail at once
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Engine.UnitLibrary/ParallelProgressMeter.cs, Curl.Engine.UnitTests/ParallelProgressMeterTests.cs, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelMeterFirstDrawTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-12-02
---
# BL-6183 — Draw the -Z progress meter's first lines after the failure lines of transfers that fail at once

## Goal

A `-Z` run without `-s` writes its `curl: (N)` lines and the progress meter's first lines in curl
8.22.0's order when some transfers fail before the others are answered.

## Context

Found by BL-6172 (measured 2026-11-29, curl 8.22.0, Windows; ADR-1509 "Not copied").
`-Z --etag-save nodir/x '<url>/{a,a2}' --next -o o <url>/b --next <url>/d` against a loopback server
answering after 200 ms: curl writes both `curl: (3) No URL set` lines before the meter's header; Curl
writes the header and a first status line before them. Final `Xfers` is 3 in both.

## Acceptance criteria

- [x] The command line above writes its warning, failure lines and meter header in curl 8.22.0's order.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the order.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

The meter lives in Curl.Engine.UnitLibrary, so touches was widened. Decision in ADR-1526: the meter is held until the first batch has started, only when it holds transfers with no URL, since holding it for every first batch broke the measured 8.21 draws. The failure-lines order is pinned by a runner test; the engine test covers the hold.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9802f6c8 6a7dee18 3d836d5e.
- 2026-12-02: Doing -> Done. A -Z run draws its meter's first lines after the failure lines of first-batch transfers with no URL
