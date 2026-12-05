---
id: BL-6366
title: Fix AF-1016: BL-6019 was logged DONE while the board still had it in Doing; its Done move stayed in an unapplied stash and the task was blocked and re-run
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-04
completed:
---
# BL-6366 — Fix AF-1016: BL-6019 was logged DONE while the board still had it in Doing; its Done move stayed in an unapplied stash and the task was blocked and re-run

## Goal

The cause of the factory behaviour the audit office reported as AF-1016 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1016 (High, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1016-bl-6019-was-logged-done-while-the-board-still-had.md`.

Location: `logs/DarkFactory-20261126-083150-L10.log:36`

Location: `logs/DarkFactory-20261126-083150-L10.log:36`

Lane 10: 'move Done ok' 11:52:52, 'commit ok' 11:55:00, 'killed: timed out after 120 min' 11:55:31, 'stash uncommitted work kept' 11:55:41. Quality measurement then ran 11:55:51 to 14:22:10, and at 14:49:23 the lane logged 'BL-6019 DONE 2026-11-26: Backlog -> Doing. Criteria at claim...', a DONE line quoting a claim, not a Done move. It is the only DONE line in the lane logs without '-> Done'. Stash 6e44fcdd (darkfactory BL-6019 20261126-083150) deletes the Tasks/Doing file and holds an untracked Tasks/Done copy. The code fix 4ead99cc63 was integrated, so code was not lost; the board change was. At 17:48:15 the next shift moved the task Doing -> Blocked as held by no lane (c2a888c7fe), and it stayed there until a259e870db at 11-27 13:07. Lane 2 then reported 'stash 6e44fcdd from an earlier run did not apply cleanly' (DarkFactory-20261127-125310-L2.log:3) and re-ran it on opus (13 turns, 16.8 min) to verify and mark it Done. BL-6028, BL-6033 and BL-6024 had been requeued waiting on BL-6019, which held TcpConnector.cs. Rated High under 'a stash never recovered'; the loss was limited to the task record, about 19 hours blocked and one re-run.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-2026112*-L*.log -Pattern 'BL-6019 +(move|commit|end|stash|DONE)'; git stash list --format='%h %gs' | Select-String 'BL-6019'
```

- Expected: A lane logs DONE only when the integrated board has the task in Done, and no stash holding its Done move is left unapplied.
- Actual: L10 14:49:23 'BL-6019 DONE 2026-11-26: Backlog -> Doing...'; L2 13:10:58 next day 'stash 6e44fcdd from an earlier run did not apply cleanly'; the stash is still listed.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
