---
id: AF-1102
title: CI run 51224074808 (07697b08) was not filed or fixed within 30 minutes; red for 75.6 minutes
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:logs:run-51224074808:ci-red
reproduction: none
task: BL-7576
tasks: BL-7576
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1102 - CI run 51224074808 (07697b08) was not filed or fixed within 30 minutes; red for 75.6 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: CI run 51224074808 (07697b08) was not filed or fixed within 30 minutes; red for 75.6 minutes.

## Evidence

Location: `logs/ci-runs.json`

The run ended 2026-12-23T03:16:24Z. BL-7009's log says CI's quality gate found HandleFramePastCoveringGoAwayAsync uncovered in this run. The fix e833f53fcf is dated 2026-12-22T21:02:14-07:00 (04:02:14Z), 45.8 minutes after the run ended. No commit or task in between names the failure. Spell 03:16:24Z to 04:32:02Z.

## Reproduction

Run from the repository root:

```powershell
git log -1 --format='%h %cI %s' e833f53fcf; Select-String -Path Tasks/Done/2026-12-22/BL-7009-*.md -Pattern 51224074808; Select-String -Path ..\logs\ci-runs.json -Pattern 51224074808
```

- Expected: A task or fix naming the failure by 2026-12-23T03:46Z.
- Actual: First fix e833f53fcf at 2026-12-23T04:02:14Z.

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
