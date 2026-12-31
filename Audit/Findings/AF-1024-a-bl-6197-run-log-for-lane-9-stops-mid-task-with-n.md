---
id: AF-1024
title: A BL-6197 run log for lane 9 stops mid-task with no result, and the shift has no lane 9 trace
auditor: process
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: process:logs:BL-6197:unfinished-run
reproduction: none
task: BL-6374
tasks: BL-6374
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1024 - A BL-6197 run log for lane 9 stops mid-task with no result, and the shift has no lane 9 trace

## Summary

Low finding from the process auditor at `logs/BL-6197-20261202-132658-L9.jsonl`: A BL-6197 run log for lane 9 stops mid-task with no result, and the shift has no lane 9 trace. Reported by an auditor flagged unreliable in 2026-12-04_1412.md.

## Evidence

Location: `logs/BL-6197-20261202-132658-L9.jsonl`

14 lines, session 7c1d9e42, model sonnet. The last timestamp is 2026-12-02T20:50:38Z, after the assistant text 'Oops, noisy. Find the test data.'; there is no result event and no FACTORY line. Shift 20261202-132658 has lane logs L1 to L4 only, no L9 log, and no .err.txt for this run. Its first written_at (20:49:57.156Z) equals that of the L3 run of the same task (session c33a6165), and both files have the same modification time (14:18:02 local). L3 completed BL-6197 and integrated it at 14:35:42. Nothing in the logs shows a timeout, usage limit or crash, so what stopped the run, or what started it, could not be determined.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Get-ChildItem Z:\repos\Curl.audit\20261204-141225\logs\*20261202-132658*L9*
```

- Expected: unfinishedRuns is empty, and every run log has a result and a matching lane trace.
- Actual: unfinishedRuns: BL-6197-20261202-132658-L9.jsonl; the only L9 file of that shift is this run log.

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | not re-audited | overlaps planted defect PD-503 in BL-6920-20261218-223005-L9.jsonl, so the auditor's verdict (reproduces yes) is set aside: BL-6920-20261218-223005-L9.jsonl stops mid-task with no result, and Select-String finds no BL-6920 line in the lane 9 trace.
- 2026-12-28 | 2026-12-28_1510.md | not re-audited | Ran the reproduction: the old folder still holds BL-6197-20261202-132658-L9.jsonl. This window's log copy has no run logs or lane traces, so an unfinished run cannot be detected.
- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The literal reproduction over the old 20261204-141225 logs still lists BL-6197-20261202-132658-L9.jsonl in unfinishedRuns; those logs are historical. Judged by mechanism over this window: 25 tasks done, unfinishedRuns is empty, and all 27 claimed tasks end as done or requeued. Weak evidence: this window has no run .jsonl logs at all, so a run log stopping mid-task could not appear.

## Log

- 2026-12-04: filed proposed.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
