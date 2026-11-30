---
id: BL-6183
title: Draw the -Z progress meter's first lines after the failure lines of transfers that fail at once
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6175]
touches: [Curl.Console/ParallelProgressMeter.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelMeterFirstDrawTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] The command line above writes its warning, failure lines and meter header in curl 8.22.0's order.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the order.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9802f6c8 6a7dee18 3d836d5e.
