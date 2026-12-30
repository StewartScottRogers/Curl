---
id: AF-1138
title: Failed CI run 52803494811 has no filing or covering task on record and stayed red for 62 minutes
auditor: process
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: process:logs:ci-run-52803494811:ci-red
reproduction: none
task: BL-7680
tasks: BL-7680
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1138 - Failed CI run 52803494811 has no filing or covering task on record and stayed red for 62 minutes

## Summary

Low finding from the process auditor at `logs/ci-runs.json`: Failed CI run 52803494811 has no filing or covering task on record and stayed red for 62 minutes.

## Evidence

Location: `logs/ci-runs.json`

Run 52803494811 (failure, head 665c033de7, a task-record commit) was created 2026-12-30T17:33:30Z and ended 17:57:38Z. The next green run, 52816011621, ended 18:59:36Z, 62 minutes later. No copied log has a 'ci' trace line naming it and no task file names it. The commits in the following 30 minutes (6f57a182a5, BL-7643, claimed before the run) do not mention it. The next run, 52810766809 on 6f57a182a5, also failed (ended 18:28:27Z) and was answered by 1da80c4f1e (BL-7643) at 18:43:54Z, so that second run is counted as covered. The failing test of 52803494811 was not read, so cover by a live task that names the test cannot be ruled out.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-28 -LogRoot Z:\repos\Curl.audit\20261230-132323\logs -CiRunsJson Z:\repos\Curl.audit\20261230-132323\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261230-132323\logs\DarkFactory-*.log,Tasks\Done\*.md -Pattern 52803494811
```

- Expected: A trace line or task names the run within 30 minutes of 17:57:38Z, or a green run ends by then.
- Actual: ciRedSpells holds runId 52803494811, 17:57:38Z to 18:59:36Z, 61.97 minutes; Select-String finds no match.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
