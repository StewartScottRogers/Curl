---
id: BL-6374
title: Fix AF-1024: A BL-6197 run log for lane 9 stops mid-task with no result, and the shift has no lane 9 trace
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-04
completed:
---
# BL-6374 — Fix AF-1024: A BL-6197 run log for lane 9 stops mid-task with no result, and the shift has no lane 9 trace

## Goal

The cause of the factory behaviour the audit office reported as AF-1024 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1024 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1024-a-bl-6197-run-log-for-lane-9-stops-mid-task-with-n.md`.

Location: `logs/BL-6197-20261202-132658-L9.jsonl`

Location: `logs/BL-6197-20261202-132658-L9.jsonl`

14 lines, session 7c1d9e42, model sonnet. The last timestamp is 2026-12-02T20:50:38Z, after the assistant text 'Oops, noisy. Find the test data.'; there is no result event and no FACTORY line. Shift 20261202-132658 has lane logs L1 to L4 only, no L9 log, and no .err.txt for this run. Its first written_at (20:49:57.156Z) equals that of the L3 run of the same task (session c33a6165), and both files have the same modification time (14:18:02 local). L3 completed BL-6197 and integrated it at 14:35:42. Nothing in the logs shows a timeout, usage limit or crash, so what stopped the run, or what started it, could not be determined.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Get-ChildItem Z:\repos\Curl.audit\20261204-141225\logs\*20261202-132658*L9*
```

- Expected: unfinishedRuns is empty, and every run log has a result and a matching lane trace.
- Actual: unfinishedRuns: BL-6197-20261202-132658-L9.jsonl; the only L9 file of that shift is this run log.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
