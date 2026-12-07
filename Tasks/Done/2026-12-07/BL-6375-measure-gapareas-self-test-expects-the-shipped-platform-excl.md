---
id: BL-6375
title: Measure-GapAreas self-test expects the shipped platform exclusions as they are now
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Gap/Tools/Measure-GapAreas.ps1]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6375 — Measure-GapAreas self-test expects the shipped platform exclusions as they are now

## Goal

`powershell -File Gap/Tools/Measure-GapAreas.ps1 -SelfTest` exits 0.

## Context

Its case "the shipped platform exclusions are the five ADR-0786 HTTP/2 items on Windows and the
two ADR-1282 HTTP/3 options on every platform" hard-codes 7 exclusions, but
`Gap/Baselines/platform-exclusions.json` now lists more, so the case fails. Found on 2026-12-04
during the folder move (ADR-1540); it fails the same on the tree before the move. `Gap/` is an
audit path: interactive only, and the change reaches master through the `gap` or `audit` branch.

## Acceptance criteria

- [x] The case checks the exclusions `platform-exclusions.json` ships, each with the ADR that decided it, rather than a fixed count of 7.
- [x] `Gap/Tools/Measure-GapAreas.ps1 -SelfTest` exits 0 on Windows.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Fixed on the `gap` branch in 45e5b98c9b: the case now checks that the HTTP/2 and HTTP/3 keys are present, that Linux and macOS carry only ADR-1282 items, and that each entry's `decided:ADR-####` names an existing ADR. Merged to master by PR #465 (30c4c2028f) with CI green on Windows, Linux and macOS.
- 2026-12-04: Backlog -> Doing. Gap PR #465 carries the fix Criteria at claim: 376eea46 cc907247.
- 2026-12-04: Doing -> Done. Gap PR #465 merged with CI green
