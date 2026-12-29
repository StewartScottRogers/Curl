---
id: AF-1104
title: CI run 51517751667 (1637c2ba) was first answered about 43 minutes after it ended; red for 84.5 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-51517751667:ci-red
reproduction: none
task: BL-7578
tasks: BL-7578
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1104 - CI run 51517751667 (1637c2ba) was first answered about 43 minutes after it ended; red for 84.5 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 51517751667 (1637c2ba) was first answered about 43 minutes after it ended; red for 84.5 minutes.

## Evidence

Location: `logs/ci-runs.json`

The run ended 2026-12-24T06:14:25Z. BL-7146's notes say Linux CI runs 51517751667 and 51522980385 failed one row of ConnectMultiplexedAsync_WithCaNativeOnTheWindowsBuild_... (--cacert <other> --capath). The fix 9a23eebc31 is dated 2026-12-23T23:57:21-07:00 (06:57:21Z), 43 minutes later, and says the row 'failed on every Linux run'. The second run 51522980385 failed on the same row in the meantime. Spell 06:14:25Z to 07:38:55Z; BL-7295 (test1173 timeout, run 51531539902) extended it.

## Reproduction

Run from the repository root:

```powershell
git log -1 --format='%h %cI %s' 9a23eebc31; Select-String -Path Tasks/Done/2026-12-24/BL-7146-*.md -Pattern 51517751667; Select-String -Path ..\logs\ci-runs.json -Pattern 51517751667
```

- Expected: A task or fix naming the failure by 2026-12-24T06:44Z.
- Actual: First fix 9a23eebc31 at 2026-12-24T06:57:21Z.

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
