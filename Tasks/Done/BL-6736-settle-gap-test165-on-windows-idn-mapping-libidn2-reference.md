---
id: BL-6736
title: Settle gap test165 on Windows: IDN ß mapping (libidn2 reference vs WinIDN)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-11
completed: 2026-12-12
---
# BL-6736 — Settle gap test165 on Windows: IDN ß mapping (libidn2 reference vs WinIDN)

## Goal

Settle gap case test165 on Windows: decide whether Curl or the reference is wrong.

## Context

Gap run 2026-12-11_1826. The reference (PortableGit curl 8.23.0, libidn2) sends xn--groe-xna.de; Curl on Windows sends grosse.de, as WinIDN does. ADR-1570 makes Windows transitional on purpose.

## Acceptance criteria

- [x] The decision is recorded in ADR-1634 and indexed.
- [x] The Windows exclusion line is in Notes for the interactive session.

## Notes

Exclusion for `Gap/Baselines/platform-exclusions.json` (not committed here, Gap/ is guarded):

    { "key": "behaviour:test165", "platform": "windows", "reason": "decided:ADR-1634" },

The Windows exclusion for behaviour:test165 (decided:ADR-1634) reached master in PR #490 (63a566fce4) on 2026-12-12; Measure-GapAreas.ps1 -SelfTest 0 FAIL.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 80dd22b9 6f774662.
- 2026-12-11: Doing -> Blocked. waiting for the Gap/ exclusion PR (behaviour:test165, windows, decided:ADR-1634)
- 2026-12-12: Blocked -> Doing. Criteria at claim: 80dd22b9 6f774662.
- 2026-12-12: Doing -> Done. test165 Windows exclusion on master (PR #490)
