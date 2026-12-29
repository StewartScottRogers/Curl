---
id: AF-1105
title: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured
auditor: process
severity: Low
status: proposed
reason:
key: process:logs:DarkFactory-logs:unmeasured
reproduction: none
task: none
tasks:
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1105 - The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured

## Summary

Low finding from the process auditor at `logs`: The period's work left no lane or run logs, so tokens, cost, task times and lane waits cannot be measured.

## Evidence

Location: `logs`

The log folder holds only ci-runs.json and lane1-verify*/lane1-e2e files: no DarkFactory-*.log and no .jsonl. The tool prints tasksDone 0, requeues 0, laneMinutes 0 and costUsd 0, while task logs dated 2026-12-19 to 2026-12-28 show 631 tasks reaching Done, 31 claimed more than once and 35 Doing -> Backlog moves. Those metrics are reported null. The kind 'unmeasured' is outside the listed vocabulary because none of the listed kinds fits.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-19 -LogRoot ..\logs -CiRunsJson ..\logs\ci-runs.json
```

- Expected: tasksDone, laneMinutes, tokens and cost reflect the work done in the period.
- Actual: tasksDone 0, laneMinutes 0, tokensInput 0, costUsd 0.

## Re-audits

## Log

- 2026-12-28: filed proposed.
