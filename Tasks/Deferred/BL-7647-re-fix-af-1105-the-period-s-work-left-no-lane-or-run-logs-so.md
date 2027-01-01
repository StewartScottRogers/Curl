---
id: BL-7647
title: Re-fix AF-1105: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-30
completed:
---
# BL-7647 — Re-fix AF-1105: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured

## Goal

The cause of the factory behaviour the audit office reported as AF-1105 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1105 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1105-the-period-s-work-left-no-lane-or-run-logs-so-toke.md`.

Re-fix: the earlier task(s) BL-7579 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-30 | 2026-12-30_1323.md | reproduces: yes | Ran with -Since 2026-12-19 -LogRoot ..\logs: tokensInput, tokensOutput and costUsd are all 0, laneIdleMinutes is 0, and ..\logs holds no BL-*.jsonl. Claim lines read 'tokens=unknown cost=unknown', traces hold no wait lines, and DONE is stamped when the coordinator sees it on the board, so task times are only upper bounds.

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

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-31: Backlog -> Deferred. Stewart 2026-12-31: needs a factory shift to measure, and shifts are stopped since 2026-12-02. The finding stays accepted.
