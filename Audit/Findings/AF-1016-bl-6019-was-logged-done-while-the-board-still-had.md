---
id: AF-1016
title: BL-6019 was logged DONE while the board still had it in Doing; its Done move stayed in an unapplied stash and the task was blocked and re-run
auditor: process
severity: High
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces.
key: process:logs:BL-6019:lost-work
reproduction: none
task: BL-6366
tasks: BL-6366
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: reliable-reaudit
closed-by: 2026-12-19_0307.md
---
# AF-1016 - BL-6019 was logged DONE while the board still had it in Doing; its Done move stayed in an unapplied stash and the task was blocked and re-run

## Summary

High finding from the process auditor at `logs/DarkFactory-20261126-083150-L10.log:36`: BL-6019 was logged DONE while the board still had it in Doing; its Done move stayed in an unapplied stash and the task was blocked and re-run. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/DarkFactory-20261126-083150-L10.log:36`

Lane 10: 'move Done ok' 11:52:52, 'commit ok' 11:55:00, 'killed: timed out after 120 min' 11:55:31, 'stash uncommitted work kept' 11:55:41. Quality measurement then ran 11:55:51 to 14:22:10, and at 14:49:23 the lane logged 'BL-6019 DONE 2026-11-26: Backlog -> Doing. Criteria at claim...', a DONE line quoting a claim, not a Done move. It is the only DONE line in the lane logs without '-> Done'. Stash 6e44fcdd (darkfactory BL-6019 20261126-083150) deletes the Tasks/Doing file and holds an untracked Tasks/Done copy. The code fix 4ead99cc63 was integrated, so code was not lost; the board change was. At 17:48:15 the next shift moved the task Doing -> Blocked as held by no lane (c2a888c7fe), and it stayed there until a259e870db at 11-27 13:07. Lane 2 then reported 'stash 6e44fcdd from an earlier run did not apply cleanly' (DarkFactory-20261127-125310-L2.log:3) and re-ran it on opus (13 turns, 16.8 min) to verify and mark it Done. BL-6028, BL-6033 and BL-6024 had been requeued waiting on BL-6019, which held TcpConnector.cs. Rated High under 'a stash never recovered'; the loss was limited to the task record, about 19 hours blocked and one re-run.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-2026112*-L*.log -Pattern 'BL-6019 +(move|commit|end|stash|DONE)'; git stash list --format='%h %gs' | Select-String 'BL-6019'
```

- Expected: A lane logs DONE only when the integrated board has the task in Done, and no stash holding its Done move is left unapplied.
- Actual: L10 14:49:23 'BL-6019 DONE 2026-11-26: Backlog -> Doing...'; L2 13:10:58 next day 'stash 6e44fcdd from an earlier run did not apply cleanly'; the stash is still listed.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Run over this audit's log copy (-Since 2026-12-18): no BL-6019 line. The one DONE task, BL-6918, is in Done on the board with its commit 4b5f133edd, and no stash names BL-6918 or BL-6920. The old BL-6019 stash 6e44fcdde5 is still listed, which is the past incident and not a recurrence.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces.
