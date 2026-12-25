---
id: BL-7371
title: Pin both ends of the parallel host wait's --max-time so coverage does not depend on timing
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7371 — Pin both ends of the parallel host wait's --max-time so coverage does not depend on timing

## Goal

Every fast test run covers both ways `WaitForHostWithinMaxTimeAsync` ends a `-Z` transfer with exit 28, whatever the timing.

## Context

CI run 51724573188 (11e9179c6c, only FTP test changes) failed in its quality job alone: `CurlCommandRunner.WaitForHostWithinMaxTimeAsync` had 90.48% line coverage, lines 115 and 116 of `CurlCommandRunner.ParallelHostWait.cs` uncovered. Run 51723002546 before it passed with the same product code. Lines 115-116 are the catch for a wait `-m` cancels; which way the existing test ends depends on which timer fires first.

## Acceptance criteria

- [ ] A focused test in `Curl.Console.UnitTests` reaches lines 115-116 every time, and one reaches lines 124-125 every time; run alone with coverage 20 times each, the lines are covered in all 20.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: f4c77506.
