---
id: BL-7424
title: Make Measure-CodeQuality.sh -SkipTestRun name stale coverage as the ps1 does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Measure-CodeQuality.sh]
requirement: none
created: 2026-12-26
completed:
---
# BL-7424 — Make Measure-CodeQuality.sh -SkipTestRun name stale coverage as the ps1 does

## Goal

`Measure-CodeQuality.sh -SkipTestRun` names stale coverage and stops, as `Measure-CodeQuality.ps1` does.

## Context

BL-7086 added the check to the PowerShell script only. See its `Find-StaleCoverage`.

## Acceptance criteria

- [ ] With a stale copy of a library in one test output folder, or a library built again after the report, the script names the file and exits non-zero.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ffa02111.
