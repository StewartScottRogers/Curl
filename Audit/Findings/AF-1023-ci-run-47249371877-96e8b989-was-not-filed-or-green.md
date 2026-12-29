---
id: AF-1023
title: CI run 47249371877 (96e8b989) was not filed or green within 30 minutes; red for 60.07 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-47249371877:ci-red
reproduction: none
task: BL-6928
tasks: BL-6373, BL-6928
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1023 - CI run 47249371877 (96e8b989) was not filed or green within 30 minutes; red for 60.07 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 47249371877 (96e8b989) was not filed or green within 30 minutes; red for 60.07 minutes. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/ci-runs.json`

The run failed on the merge commit 96e8b989b4, ending 2026-12-04T02:51:54Z. No coordinator log, task file or commit names it. The next green run ended 03:51:58Z, 60 minutes later. The failing test was not established.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47249371877; git log f039550068 --grep=47249371877 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 60.07 min, runId 47249371877; no log line or commit names it.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50449939945 was not filed or green within 30 minutes (55.4 minutes to green, never named).
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: no log hit or commit for 47249371877. This window: 51224074808 fixed after 45.8 minutes, red 75.6 minutes.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
