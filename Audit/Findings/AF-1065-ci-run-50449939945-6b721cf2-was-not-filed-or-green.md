---
id: AF-1065
title: CI run 50449939945 (6b721cf2) was not filed or green within 30 minutes; red for 55.35 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:50449939945:ci-red
reproduction: none
task: BL-6969
tasks: BL-6969
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1065 - CI run 50449939945 (6b721cf2) was not filed or green within 30 minutes; red for 55.35 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 50449939945 (6b721cf2) was not filed or green within 30 minutes; red for 55.35 minutes.

## Evidence

Location: `logs/ci-runs.json`

Spell 2026-12-19T06:08:05Z to 07:03:26Z. No task or commit names this run or the next failure, 50451336496 (ended 06:29:32Z, 33.9 minutes before green). The turning commit is 6b721cf2d1 ('file gap tasks from 2026-12-18_2049'). The failing test is not in the copied data. The gap branch's PR #507 was merged during this spell (6b045246c2, 06:18:03Z); it was not a work/dark-factory merge.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-18 -LogRoot Z:\repos\Curl.audit\20261219-030737\logs -CiRunsJson Z:\repos\Curl.audit\20261219-030737\logs\ci-runs.json; Select-String -Path Tasks\*\*.md,Tasks\Done\*\*.md -Pattern 50449939945
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell of 55.35 minutes for run 50449939945; no task names it.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: the old window still gives a 55.35 minute spell for 50449939945, and only fix tasks name it. This window: 51224074808 was not filed or green within 30 minutes.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
