---
id: BL-7086
title: Stop Measure-CodeQuality.ps1 -SkipTestRun from counting stale library copies
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Measure-CodeQuality.ps1]
requirement: none
created: 2026-12-22
completed:
---
# BL-7086 — Stop Measure-CodeQuality.ps1 -SkipTestRun from counting stale library copies

## Goal

`Measure-CodeQuality.ps1 -SkipTestRun` gives the same result as a full run on the same coverage.

## Context

Reported by the lane that fixed BL-6994: it miscounts when a test output folder holds an older copy of a library. Reproduce it first.

## Acceptance criteria

- [ ] With a stale copy planted in one test output folder, the script reports the right numbers or names the stale file and stops.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 6ae0d2d6 c271975f efc6e1b7.
