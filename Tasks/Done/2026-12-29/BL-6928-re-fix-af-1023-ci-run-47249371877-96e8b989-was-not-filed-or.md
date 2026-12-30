---
id: BL-6928
title: Re-fix AF-1023: CI run 47249371877 (96e8b989) was not filed or green within 30 minutes; red for 60.07 minutes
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
# BL-6928 — Re-fix AF-1023: CI run 47249371877 (96e8b989) was not filed or green within 30 minutes; red for 60.07 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1023 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1023 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1023-ci-run-47249371877-96e8b989-was-not-filed-or-green.md`.

Re-fix: the earlier task(s) BL-6373 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50449939945 was not filed or green within 30 minutes (55.4 minutes to green, never named).

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run failed on the merge commit 96e8b989b4, ending 2026-12-04T02:51:54Z. No coordinator log, task file or commit names it. The next green run ended 03:51:58Z, 60 minutes later. The failing test was not established.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47249371877; git log f039550068 --grep=47249371877 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 60.07 min, runId 47249371877; no log line or commit names it.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] This task is obsolete, and closes without a change: Stewart closed AF-1023.

## Notes

- 2026-12-29: Stewart closed AF-1023 as a past event that no change can repair. No code was changed for this task; its criteria were replaced by the one above while it was in the Backlog.


## Log

- 2026-12-19: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 02137b9d.
- 2026-12-29: Doing -> Done. Obsolete: Stewart closed its finding as a past event
