---
id: AF-1101
title: BL-7348 was claimed 3 times and sent back from Doing to Backlog twice
auditor: process
severity: Low
status: closed
reason: Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
key: process:BL-7348:BL-7348:redone-work
reproduction: none
task: BL-7575
tasks: BL-7575
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-29
closed-how: stewart
closed-by: stewart
---
# AF-1101 - BL-7348 was claimed 3 times and sent back from Doing to Backlog twice

## Summary

Low finding from the process auditor at `Tasks/Done/2026-12-26/BL-7348-find-why-the-silent-server-socket-action-test-fails-on-a-bus.md`: BL-7348 was claimed 3 times and sent back from Doing to Backlog twice.

## Evidence

Location: `Tasks/Done/2026-12-26/BL-7348-find-why-the-silent-server-socket-action-test-fails-on-a-bus.md`

Log: claimed 2026-12-24, put back the same day 'for an urgent CI fix (WaitForHostWithinMaxTimeAsync coverage)'; claimed 12-25, put back because 'the coordinator widened its criteria while it was claimed; claiming it again with them'; claimed again 12-25, Done. One return was a CI-fix preemption, the other a criteria edit on a live claim.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Tasks/Done/2026-12-26/BL-7348-*.md -Pattern 'Backlog -> Doing|Doing -> Backlog'
```

- Expected: At most 2 claims and fewer than 2 returns to Backlog.
- Actual: 3 'Backlog -> Doing' lines and 2 'Doing -> Backlog' lines.

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-29: accepted -> closed. Stewart closed it on 2026-12-29: it records one past event, which no change can repair, so every re-audit would find it again. Not evidence that the cause is fixed; new cases are still reported.
