---
id: AF-1022
title: CI run 47201107878 (f2dd73c3) was not filed or green within 30 minutes; red for 211.12 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-47201107878:ci-red
reproduction: none
task: BL-6927
tasks: BL-6372, BL-6927
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1022 - CI run 47201107878 (f2dd73c3) was not filed or green within 30 minutes; red for 211.12 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 47201107878 (f2dd73c3) was not filed or green within 30 minutes; red for 211.12 minutes. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T21:22:51Z. No coordinator log, task file or commit names it or the later failed runs 47201747993 and 47224311262. The first CI-failure task to appear in git afterwards, the Lib2095 quality-gate fix (b1d06b8c83, 23:16:03Z, later renumbered BL-6342), arrived already Done 113 minutes later and names no run. Green again 2026-12-04T00:53:58Z.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47201107878; git log f039550068 --grep=47201107878 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 211.12 min, runId 47201107878; no log line, task or commit names it.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50461287509 was not filed or green within 30 minutes (65.5 to file, 91.2 to green).
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: no log hit or commit for 47201107878. This window: 51517751667 answered after 43 minutes, red 84.5 minutes.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
