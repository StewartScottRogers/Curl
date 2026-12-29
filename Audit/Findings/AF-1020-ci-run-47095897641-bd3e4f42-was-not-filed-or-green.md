---
id: AF-1020
title: CI run 47095897641 (bd3e4f42) was not filed or green within 30 minutes; red for 196.7 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-47095897641:ci-red
reproduction: none
task: BL-6925
tasks: BL-6370, BL-6925
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1020 - CI run 47095897641 (bd3e4f42) was not filed or green within 30 minutes; red for 196.7 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 47095897641 (bd3e4f42) was not filed or green within 30 minutes; red for 196.7 minutes. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T11:44:38Z. No coordinator log, task file or commit names it. The first CI-failure task after it is BL-6297 (c0ea7c4d9e, 13:01:58Z, naming runs 47104133200 and 47105785614, first failing commit 5c830a14e4), 77 minutes later. Runs 47098739173, 47101193933, 47107702368, 47111584714 and 47116678386 also failed in the spell. Green again 15:01:20Z. The failing test of run 47095897641 itself was not established.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47095897641; git log f039550068 --grep=47095897641 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 196.7 min, runId 47095897641; no log line or commit names it; first CI-failure filing 77 minutes after it ended.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50461287509 was filed after 65.5 minutes (BL-6921) and green after 91.2.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: no log hit or commit for 47095897641. This window: 51450642650 not filed, red 65.7 minutes.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
