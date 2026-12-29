---
id: AF-1100
title: BL-7389 was claimed 5 times and sent back from Doing to Backlog 4 times before it was Done
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:BL-7389:BL-7389:redone-work
reproduction: none
task: BL-7574
tasks: BL-7574
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1100 - BL-7389 was claimed 5 times and sent back from Doing to Backlog 4 times before it was Done

## Summary

Low finding from the process auditor at `Tasks/Done/2026-12-28/BL-7389-word-a-reset-under-k-as-curl-does-on-windows-when-the-server.md`: BL-7389 was claimed 5 times and sent back from Doing to Backlog 4 times before it was Done.

## Evidence

Location: `Tasks/Done/2026-12-28/BL-7389-word-a-reset-under-k-as-curl-does-on-windows-when-the-server.md`

Log: claimed 2026-12-25, 12-26, 12-27, 12-27 and 12-28; Doing -> Backlog on 12-26 (twice), 12-27 (twice). The code fix for the goal (8b27a9990b) was pushed in the first run. The later runs chased criterion 2, which required every client-certificate refusal case to match curl, including differences the 12-26 notes measured as older than the fix. The fourth return says 'No code change in this run' and that a certificate measurement harness was needed. Criterion 2 was finally ticked by the coordinating session with one case unmeasurable. Cause: a broad criterion on a narrow task, not split into its own task after the first return. Share of lane time cannot be measured (no lane logs).

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Tasks/Done/2026-12-28/BL-7389-*.md -Pattern 'Backlog -> Doing|Doing -> Backlog'
```

- Expected: At most 2 claims and fewer than 2 returns to Backlog.
- Actual: 5 'Backlog -> Doing' lines and 4 'Doing -> Backlog' lines.

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
