---
id: BL-6151
title: Fix upstream case 1275 missing the 20-second limit in a loaded fast-test run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitTests/UpstreamConformanceTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6151 — Fix upstream case 1275 missing the 20-second limit in a loaded fast-test run

## Goal

The ratchet's run of upstream case 1275 passes in a loaded fast-test run, not only alone.

## Context

Found by BL-6148 on 2026-11-29. In a whole-solution run of the fast tests,
`UpstreamCase_RunThroughCurl_HoldsTheRatchet (test1275)` in `Curl.Conformance.UnitTests`
failed after 40 s with `curl did not finish within 20 seconds`. Run alone
(`--filter "Name~test1275"`) it passed in 801 ms. It was the only failure of the run.
Start at `Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:124` and find what the
case waits on under load before changing any limit.

## Acceptance criteria

- [ ] The Notes name what made case 1275 miss the limit under load.
- [ ] Upstream case 1275 passes in a whole-solution fast-test run, and `Curl.Conformance.UnitTests` passes.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 1e5cf90c b3cd766a.
