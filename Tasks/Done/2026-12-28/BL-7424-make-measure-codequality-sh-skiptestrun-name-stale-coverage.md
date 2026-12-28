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
completed: 2026-12-28
---
# BL-7424 — Make Measure-CodeQuality.sh -SkipTestRun name stale coverage as the ps1 does

## Goal

`Measure-CodeQuality.sh -SkipTestRun` names stale coverage and stops, as `Measure-CodeQuality.ps1` does.

## Context

BL-7086 added the check to the PowerShell script only. See its `Find-StaleCoverage`.

## Acceptance criteria

- [x] With a stale copy of a library in one test output folder, or a library built again after the report, the script names the file and exits non-zero.

## Notes

- Done in 8eb44852cc. The `.sh` now does what `Find-StaleCoverage` does. Checked in a Linux container: a differing copy and a report older than the build are both named with exit 1; a fresh report on matching copies is scored. No gate changed. Under Git Bash on Windows the script's existing project inventory takes minutes.

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ffa02111.
- 2026-12-28: Doing -> Done. CI run 52321567200 passed
