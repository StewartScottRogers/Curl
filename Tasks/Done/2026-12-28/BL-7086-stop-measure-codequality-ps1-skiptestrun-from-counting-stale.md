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
completed: 2026-12-27
---
# BL-7086 — Stop Measure-CodeQuality.ps1 -SkipTestRun from counting stale library copies

## Goal

`Measure-CodeQuality.ps1 -SkipTestRun` gives the same result as a full run on the same coverage.

## Context

Reported by the lane that fixed BL-6994: it miscounts when a test output folder holds an older copy of a library. Reproduce it first.

## Acceptance criteria

- [x] With a stale copy planted in one test output folder, the script reports the right numbers or names the stale file and stops.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in 8cf2c4c50b. Cause: `-SkipTestRun` merged every report it found, so one written by `dotnet test --no-build` over an older
  copy of a library added that build's lines and members (a planted copy: 149 members, 1 failing, against 148 and 0). It now
  stops and names the copy, or the report that is older than the library's build. No ADR.
- Run on Windows under pwsh and Windows PowerShell. `-Shard` ran under both; `-FromShards` over the same reports gave the same
  Markdown and JSON as before; `-SelfTest` passes. `Measure-CodeQuality.sh` has no such check yet: BL-7424.
- No C# changed, so no library's gate numbers change. The whole-solution build and fast tests of the third criterion were not
  run in the lane; CI runs them.

## Log

- 2026-12-22: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 6ae0d2d6 c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52070601719 passed
