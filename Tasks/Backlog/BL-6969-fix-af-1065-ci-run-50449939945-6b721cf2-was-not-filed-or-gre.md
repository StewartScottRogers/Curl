---
id: BL-6969
title: Fix AF-1065: CI run 50449939945 (6b721cf2) was not filed or green within 30 minutes; red for 55.35 minutes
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
# BL-6969 — Fix AF-1065: CI run 50449939945 (6b721cf2) was not filed or green within 30 minutes; red for 55.35 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1065 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1065 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1065-ci-run-50449939945-6b721cf2-was-not-filed-or-green.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

Spell 2026-12-19T06:08:05Z to 07:03:26Z. No task or commit names this run or the next failure, 50451336496 (ended 06:29:32Z, 33.9 minutes before green). The turning commit is 6b721cf2d1 ('file gap tasks from 2026-12-18_2049'). The failing test is not in the copied data. The gap branch's PR #507 was merged during this spell (6b045246c2, 06:18:03Z); it was not a work/dark-factory merge.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-18 -LogRoot Z:\repos\Curl.audit\20261219-030737\logs -CiRunsJson Z:\repos\Curl.audit\20261219-030737\logs\ci-runs.json; Select-String -Path Tasks\*\*.md,Tasks\Done\*\*.md -Pattern 50449939945
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell of 55.35 minutes for run 50449939945; no task names it.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
