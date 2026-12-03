---
id: BL-6270
title: Fix CI quality gate: CurlCommandRunner.HeaderFileSetupFailureAsync complexity 14
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6270 — Fix CI quality gate: CurlCommandRunner.HeaderFileSetupFailureAsync complexity 14

## Goal

`CurlCommandRunner.HeaderFileSetupFailureAsync` is at cyclomatic complexity 10 or less, as the coverage
report measures it, so the CI quality gate passes.

## Context

BL-6235 (commit `ad104e1d2e`, "-D shared across --next groups under -Z") changed
`Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs:154`. CI run 47009954043's `Quality gates`
job measured the method at complexity 14.

An async method is measured from its state machine, which is stricter than `CA1502`. Extract the
per-name truncation decision into a small synchronous method, and keep behaviour identical. Do not
raise a threshold.

## Acceptance criteria

- [ ] `Measure-CodeQuality.ps1`, scoped to `Curl.Console` or run whole, reports `HeaderFileSetupFailureAsync` and any extracted method at complexity 10 or less, with 100% line and branch coverage kept.
- [ ] `ParallelDumpHeaderAcrossNextGroupsTests` and the rest of `Curl.Console.UnitTests` pass.
- [ ] `dotnet build` is clean.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 520af75f 86bdf93d 42b24d12.
