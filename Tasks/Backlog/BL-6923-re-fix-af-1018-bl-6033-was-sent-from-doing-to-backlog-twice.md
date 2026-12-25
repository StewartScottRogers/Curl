---
id: BL-6923
title: Re-fix AF-1018: BL-6033 was sent from Doing to Backlog twice, then split and deferred
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-19
completed:
---
# BL-6923 — Re-fix AF-1018: BL-6033 was sent from Doing to Backlog twice, then split and deferred

## Goal

The cause of the factory behaviour the audit office reported as AF-1018 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1018 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1018-bl-6033-was-sent-from-doing-to-backlog-twice-then.md`.

Re-fix: the earlier task(s) BL-6368 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | Same window evidence as AF-1017: BL-6918 requeued 3 times (tool: requeues 3, tasksClaimedMoreThanOnce 1) and never split or deferred.

Location: `logs/DarkFactory-20261127-214850-L1.log:64`

Location: `logs/DarkFactory-20261127-214850-L1.log:64`

Claimed 11-26 12:32:34 (L13, sonnet) and requeued 12:47:34: it needed TcpConnector.cs, held by BL-6019 in Doing. Claimed again 11-28 01:06:48 (L1, opus), ran 95.7 min, moved to Backlog at 02:41:44 with the quality gate and fast suite left for an uncommitted fix, stashed 02:42:36, split into BL-6093 and BL-6094, Deferred 02:48:09. Run costs: $1.07 + $3.23 + $0.23 split. Causes: an overlapping claim, then a task too large for one run. BL-6093, which continues the stash, is Done.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Tasks\Deferred\BL-6033-*.md -Pattern 'Doing -> Backlog'
```

- Expected: No task is claimed 3 or more times or requeued twice.
- Actual: BL-6033 claims 2; two 'Doing -> Backlog' log lines (2026-11-26 and 2026-11-28).

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
