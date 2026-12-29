---
id: AF-1066
title: CI run 50461287509 (5505c43a) was filed only after 65.5 minutes; red for 91.23 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:50461287509:ci-red
reproduction: none
task: BL-6970
tasks: BL-6970
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1066 - CI run 50461287509 (5505c43a) was filed only after 65.5 minutes; red for 91.23 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 50461287509 (5505c43a) was filed only after 65.5 minutes; red for 91.23 minutes.

## Evidence

Location: `logs/ci-runs.json`

The run ended 2026-12-19T08:04:40Z. The first task for the spell, BL-6921, was added at 09:10:12Z (eea862b906) and names the later run 50466553381: the Cgr223 test pinned one OpenSSL version's error code, introduced by 86327b7f98, which 5505c43a contains. Green came at 09:35:54Z (50469724742). That the first run failed on the same test is inferred from ancestry, not read from its job log.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-18 -LogRoot Z:\repos\Curl.audit\20261219-030737\logs -CiRunsJson Z:\repos\Curl.audit\20261219-030737\logs\ci-runs.json; git log --diff-filter=A --format='%h %cI' -- 'Tasks/*/BL-6921-*'
```

- Expected: Filed or green by 08:34:40Z.
- Actual: BL-6921 added 2026-12-19T02:10:12-07:00 (09:10:12Z); spell of 91.23 minutes.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the reproduction: BL-6921 added at eea862b906, 2026-12-19T02:10:12-07:00. This window shows late answers again: 51224074808 at 45.8 minutes and 51517751667 at 43 minutes.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
