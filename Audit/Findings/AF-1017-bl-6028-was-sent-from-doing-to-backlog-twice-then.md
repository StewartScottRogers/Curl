---
id: AF-1017
title: BL-6028 was sent from Doing to Backlog twice, then split and deferred
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:BL-6028:redone-work
reproduction: none
task: BL-6922
tasks: BL-6367, BL-6922
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1017 - BL-6028 was sent from Doing to Backlog twice, then split and deferred

## Summary

Low finding from the process auditor at `logs/DarkFactory-20261127-125310-L2.log:64`: BL-6028 was sent from Doing to Backlog twice, then split and deferred. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/DarkFactory-20261127-125310-L2.log:64`

Claimed 11-26 11:58:54 (L13, sonnet) and requeued 12:31:23: it needed TcpConnector.cs, held by BL-6019 in Doing. Claimed again 11-27 16:43:06 (L2, opus), ran 109.8 min, moved to Backlog at 18:32:48 with the code uncommitted and unmeasured (quality run and an https timing difference left), stashed 18:33:13, split run 18:33:14, Deferred 18:40:55 into BL-6081 and BL-6082. The task Log has two 'Doing -> Backlog' lines. Run costs: $0.97 + $3.31 + $0.23 split. Causes: a claim that overlapped a file held by another task, then a task too large for one run. The stashed work was continued by BL-6081, which is Done.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Tasks\Deferred\BL-6028-*.md -Pattern 'Doing -> Backlog'
```

- Expected: No task is claimed 3 or more times or requeued twice.
- Actual: BL-6028 claims 2; two 'Doing -> Backlog' log lines (2026-11-26 and 2026-11-27).

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | The redone-work rule is crossed again: lane 9 sent BL-6918 back to Backlog at 18:48:05, 19:48:05 and 20:48:05 and claimed it a 4th time, with no split or block. The logged reason is 'run ended without FACTORY: DONE', not BL-6028's held file. The task's own Log does not record these moves.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | The reproduction ran: BL-6028 still shows two Doing -> Backlog lines and the split. By mechanism, this window has a task returned to Backlog repeatedly: BL-7389, 4 returns (2026-12-26 to 12-27), finished by session lanes.

## Log

- 2026-12-04: filed proposed.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
