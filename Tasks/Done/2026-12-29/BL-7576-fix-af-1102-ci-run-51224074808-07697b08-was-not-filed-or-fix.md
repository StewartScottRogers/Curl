---
id: BL-7576
title: Fix AF-1102: CI run 51224074808 (07697b08) was not filed or fixed within 30 minutes; red for 75.6 minutes
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7576 — Fix AF-1102: CI run 51224074808 (07697b08) was not filed or fixed within 30 minutes; red for 75.6 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1102 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1102 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1102-ci-run-51224074808-07697b08-was-not-filed-or-fixed.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run ended 2026-12-23T03:16:24Z. BL-7009's log says CI's quality gate found HandleFramePastCoveringGoAwayAsync uncovered in this run. The fix e833f53fcf is dated 2026-12-22T21:02:14-07:00 (04:02:14Z), 45.8 minutes after the run ended. No commit or task in between names the failure. Spell 03:16:24Z to 04:32:02Z.

Reproduction, from the finding:

Run from the repository root:

```powershell
git log -1 --format='%h %cI %s' e833f53fcf; Select-String -Path Tasks/Done/2026-12-22/BL-7009-*.md -Pattern 51224074808; Select-String -Path ..\logs\ci-runs.json -Pattern 51224074808
```

- Expected: A task or fix naming the failure by 2026-12-23T03:46Z.
- Actual: First fix e833f53fcf at 2026-12-23T04:02:14Z.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] This task is obsolete, and closes without a change: Stewart closed AF-1102.

## Notes

- 2026-12-29: Stewart closed AF-1102 as a past event that no change can repair. No code was changed for this task; its criteria were replaced by the one above while it was in the Backlog.


## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: b07d98b9.
- 2026-12-29: Doing -> Done. Obsolete: Stewart closed its finding as a past event
