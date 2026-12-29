---
id: AF-1021
title: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-47137924070:ci-red
reproduction: none
task: BL-6926
tasks: BL-6371, BL-6926
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1021 - CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T16:48:26Z. No coordinator log, task file or commit names it or the later failed run 47161986043. The nearest filing, BL-6300 (0351d9e7d2, 17:24:14Z, 36 minutes later), is a follow-up of BL-6283 and names no run. Green again 20:34:05Z. The failing test was not established.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47137924070; git log f039550068 --grep=47137924070 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 225.65 min, runId 47137924070; no log line, task or commit names it.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, runs 50449939945 and 50451336496 are named by no log, task or commit; green came 55.4 and 33.9 minutes after they ended.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: no log hit or commit for 47137924070. This window: run 51450642650 (80177280) is named by no task or commit.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
