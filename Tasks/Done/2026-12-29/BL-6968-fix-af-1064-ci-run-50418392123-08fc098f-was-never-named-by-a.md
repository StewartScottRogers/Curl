---
id: BL-6968
title: Fix AF-1064: CI run 50418392123 (08fc098f) was never named by a task and CI stayed red for 152.7 minutes
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-19
completed: 2026-12-29
---
# BL-6968 — Fix AF-1064: CI run 50418392123 (08fc098f) was never named by a task and CI stayed red for 152.7 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1064 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1064 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1064-ci-run-50418392123-08fc098f-was-never-named-by-a-t.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run ended 2026-12-19T00:53:42Z; the next success (50435467590, 60f1c1cf) ended 03:26:23Z. No task or commit names the run. The first CI-failure task added afterwards is BL-6917 (43355bd3cb, 01:45:17Z, 51.6 minutes later). It names run 50422462203 and a fault from 02e0bf9e87, which is not an ancestor of 08fc098f, so it does not cover this run's commit. The failing test is not in the copied data. The turning commit is 08fc098f13 (BL-6896). The run ended 8.5 minutes before the copied lane log's first line, so this rests on git and the task files, not a coordinator trace. Later runs in the spell were covered or filed by BL-6917 and BL-6919.

Reproduction, from the finding:

Run from the repository root:

```powershell
git log --all --grep=50418392123 --oneline; Select-String -Path Tasks\*\*.md,Tasks\Done\*\*.md -Pattern 50418392123
```

- Expected: A task filed or covering the run within 30 minutes of 00:53:42Z.
- Actual: No output; CI next green at 03:26:23Z.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] This task is obsolete, and closes without a change: Stewart closed AF-1064.

## Notes

- 2026-12-29: Stewart closed AF-1064 as a past event that no change can repair. No code was changed for this task; its criteria were replaced by the one above while it was in the Backlog.


## Log

- 2026-12-19: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 40f6be3e.
- 2026-12-29: Doing -> Done. Obsolete: Stewart closed its finding as a past event
