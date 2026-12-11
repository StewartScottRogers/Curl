---
id: BL-6722
title: Land the Windows reference-build exclusions for ADR-1622, 1623 and 1624 in Gap/ through a branch from master
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Gap/Baselines/platform-exclusions.json, Gap/README.md]
requirement: none
created: 2026-12-11
completed:
---
# BL-6722 — Land the Windows reference-build exclusions for ADR-1622, 1623 and 1624 in Gap/ through a branch from master

## Goal

On Windows, the gap office measures every upstream case that differs from the System32 reference curl only because that build lacks brotli, zstd, PSL or the built-in manual as `excluded` with its ADR, so the cross-check stops flagging them.

## Context

The 2026-12-11 gap triage settled these cases as reference-build artefacts, not Curl defects. `Gap/` is a guarded audit path, so the exclusions cannot be committed on `work/dark-factory` (the audit-guard job fails it); they land through a branch from `master` whose PR an interactive session merges once CI is green. `Measure-GapAreas.ps1 -SelfTest` requires every cited ADR to exist on the branch, so this waits until ADR-1622, ADR-1623 and ADR-1624 have reached `master` (the next shift-end merge). PR #483 already moved the Windows HTTP/2 items to ADR-0871.

Items, all `platform: windows`:
- ADR-1622 (no brotli or zstd; Accept-Encoding): behaviour:test220, test221, test223, test224, test315, test328, test397; and test1618 (BL-6309, brotli; cite ADR-1622)
- ADR-1622 addendum (no manual): behaviour:test491
- ADR-1623 (no manual): behaviour:test428
- ADR-1624 (no brotli, zstd or PSL): behaviour:test2305, test316, test409

Each entry has the form `{ "key": "behaviour:test2305", "platform": "windows", "reason": "decided:ADR-1624" }`.

## Acceptance criteria

- [ ] ADR-1622, ADR-1623 and ADR-1624 are on `master`.
- [ ] `Gap/Baselines/platform-exclusions.json` on `master` holds a Windows entry for each item listed in Context, citing its ADR.
- [ ] `Measure-GapAreas.ps1 -SelfTest` passes on the branch; if its shipped-exclusions check names the exact set, it is updated to accept the new entries.
- [ ] The PR's CI passed on Windows, Linux and macOS and it is merged; `master` is then merged into `work/dark-factory` and pushed on its own.

## Notes

## Log

- 2026-12-11: Created.
