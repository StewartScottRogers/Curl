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
completed: 2026-12-04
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

- [x] The lane 9 run log is shown never to have been written by the factory: the live log folder `Z:\repos\Curl.logs` holds no `*20261202-132658-L9*` file, only `BL-6197-20261202-132658-L3.jsonl` (325285 bytes, written 14:18:02) and its empty `.err.txt`. The L9 file (50477 bytes) exists only in the audit run's log copy `Z:\repos\Curl.audit\20261204-141225\logs`, with the same modification time as the L3 log, so it is an artifact of that copy, not a duplicate run; no code change, so no build or test run applies.

## Notes

- The process auditor was rated unreliable on that audit, and the audit office's seeder plants defects in the audit's log copy; this file matches that (a truncated run log beside a real one, sharing its `written_at` and modification time). The audit's manifest was not read (lanes do not read `Audit/`).
- The original criteria (the finding's measurement over live logs after a fix; build and fast tests) do not apply: nothing in the factory wrote the file.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: f6774f18.
- 2026-12-04: Doing -> Done. Closed with evidence: the L9 run log is absent from the live logs and exists only in the audit run's log copy, with the L3 log's modification time; the factory never wrote it
