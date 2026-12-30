---
id: BL-7579
title: Fix AF-1105: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [DarkFactory/SessionLanes]
lane: no
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7579 — Fix AF-1105: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured

## Goal

The cause of the factory behaviour the audit office reported as AF-1105 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1105 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1105-the-period-s-work-left-no-lane-or-run-logs-so-toke.md`.

Location: `logs`

Location: `logs`

The log folder holds only ci-runs.json and lane1-verify*/lane1-e2e files: no DarkFactory-*.log and no .jsonl. The tool prints tasksDone 0, requeues 0, laneMinutes 0 and costUsd 0, while task logs dated 2026-12-19 to 2026-12-28 show 631 tasks reaching Done, 31 claimed more than once and 35 Doing -> Backlog moves. Those metrics are reported null. The kind 'unmeasured' is outside the listed vocabulary because none of the listed kinds fits.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-19 -LogRoot ..\logs -CiRunsJson ..\logs\ci-runs.json
```

- Expected: tasksDone, laneMinutes, tokens and cost reflect the work done in the period.
- Actual: tasksDone 0, laneMinutes 0, tokensInput 0, costUsd 0.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The session-lane scripts write logs that `Audit/Tools/Measure-FactoryProcess.ps1` reads as it is now: a claim, a requeue, a finished task and the lane minutes of each lane.
- [x] Tokens and cost come from the lanes' own records where these exist; where a number cannot be known, the log says so and never gives a made-up 0.
- [x] The measurement, run over logs that the new scripts wrote for real or test lanes, gives tasksDone, requeues and laneMinutes that match what happened; Notes give the command and the numbers.
- [x] The logs stay out of git, hold no secret and no prompt text, and a failure to write one never stops a lane or a closing.
- [x] `DarkFactory/SessionLanes/README.md` says which script writes what, and where.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.
## Notes

- 2026-12-29: since 2026-12-02 the work runs in session lanes, not in `RunDarkFactory.ps1`, so the missing logs are theirs. `touches` and the criteria were reworded to that while the task was in the Backlog. No audit file changes. The finding itself closes only at a re-audit.
- 2026-12-29, lane 2: `SessionLaneLog.ps1` (new) writes `<clone>.logs`; `Set-LaneStatus.ps1` and `Close-PassedTasks.ps1` call it.
  Proof on a stand-in clone and origin of its own (nothing real published or moved), in Windows PowerShell 5.1 and in pwsh:
  lanes 1, 2, 3 claimed BL-9001, 9002, 9003; lane 3 moved on to BL-9004; BL-9003 was sent back and taken again by lane 2;
  BL-9001 was closed by `Close-PassedTasks.ps1`; BL-9004 was moved to Blocked. Then
  `Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-29 -LogRoot <stand-in>.logs -CiRunsJson <[]> -CiJobsJson <[]>` gave
  tasksDone 1, requeues 1, tasksClaimedMoreThanOnce 1, and laneMinutes 4.83 (5.1) and 3.53 (pwsh): each the sum of its four
  stretches' first-to-last line times. A claim from `RunDarkFactory.ps1`'s old logs was left alone, and with a file in the
  log folder's place each script printed a warning and exit 0.
- Unknown, not measured: session lanes keep no record of tokens or cost, so claims say `tokens=unknown cost=unknown`. The
  measurement still prints 0 for both, because it has no way to show unknown; changing that is the audit office's.
- Limits: a task moved by hand is timed when `Close-PassedTasks.ps1` next sees it, so task minutes include the wait for CI;
  a lane whose session dies and resumes within 12 hours counts the gap as lane time.
- The logs start with this change: no past period gains lines.

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: b5cc14e7 03e6e96d cd1c5d33 56473230 6ee000b8 9742157d.
- 2026-12-29: Doing -> Done. CI run 52647987288 passed
