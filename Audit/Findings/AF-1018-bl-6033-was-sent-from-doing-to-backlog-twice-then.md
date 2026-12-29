---
id: AF-1018
title: BL-6033 was sent from Doing to Backlog twice, then split and deferred
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:BL-6033:redone-work
reproduction: none
task: BL-6923
tasks: BL-6368, BL-6923
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1018 - BL-6033 was sent from Doing to Backlog twice, then split and deferred

## Summary

Low finding from the process auditor at `logs/DarkFactory-20261127-214850-L1.log:64`: BL-6033 was sent from Doing to Backlog twice, then split and deferred. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/DarkFactory-20261127-214850-L1.log:64`

Claimed 11-26 12:32:34 (L13, sonnet) and requeued 12:47:34: it needed TcpConnector.cs, held by BL-6019 in Doing. Claimed again 11-28 01:06:48 (L1, opus), ran 95.7 min, moved to Backlog at 02:41:44 with the quality gate and fast suite left for an uncommitted fix, stashed 02:42:36, split into BL-6093 and BL-6094, Deferred 02:48:09. Run costs: $1.07 + $3.23 + $0.23 split. Causes: an overlapping claim, then a task too large for one run. BL-6093, which continues the stash, is Done.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Tasks\Deferred\BL-6033-*.md -Pattern 'Doing -> Backlog'
```

- Expected: No task is claimed 3 or more times or requeued twice.
- Actual: BL-6033 claims 2; two 'Doing -> Backlog' log lines (2026-11-26 and 2026-11-28).

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | Same window evidence as AF-1017: BL-6918 requeued 3 times (tool: requeues 3, tasksClaimedMoreThanOnce 1) and never split or deferred.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | The reproduction ran: BL-6033 still shows two Doing -> Backlog lines and the split. By mechanism: BL-7389 returned 4 times and BL-7348 twice in this window.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
