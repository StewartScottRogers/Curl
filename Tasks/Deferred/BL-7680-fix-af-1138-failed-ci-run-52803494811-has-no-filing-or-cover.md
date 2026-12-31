---
id: BL-7680
title: Fix AF-1138: Failed CI run 52803494811 has no filing or covering task on record and stayed red for 62 minutes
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
# BL-7680 — Fix AF-1138: Failed CI run 52803494811 has no filing or covering task on record and stayed red for 62 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1138 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1138 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1138-failed-ci-run-52803494811-has-no-filing-or-coverin.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

Run 52803494811 (failure, head 665c033de7, a task-record commit) was created 2026-12-30T17:33:30Z and ended 17:57:38Z. The next green run, 52816011621, ended 18:59:36Z, 62 minutes later. No copied log has a 'ci' trace line naming it and no task file names it. The commits in the following 30 minutes (6f57a182a5, BL-7643, claimed before the run) do not mention it. The next run, 52810766809 on 6f57a182a5, also failed (ended 18:28:27Z) and was answered by 1da80c4f1e (BL-7643) at 18:43:54Z, so that second run is counted as covered. The failing test of 52803494811 was not read, so cover by a live task that names the test cannot be ruled out.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-28 -LogRoot Z:\repos\Curl.audit\20261230-132323\logs -CiRunsJson Z:\repos\Curl.audit\20261230-132323\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261230-132323\logs\DarkFactory-*.log,Tasks\Done\*.md -Pattern 52803494811
```

- Expected: A trace line or task names the run within 30 minutes of 17:57:38Z, or a green run ends by then.
- Actual: ciRedSpells holds runId 52803494811, 17:57:38Z to 18:59:36Z, 61.97 minutes; Select-String finds no match.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-31: Backlog -> Deferred. Stewart 2026-12-31: needs a factory shift to measure, and shifts are stopped since 2026-12-02. The finding stays accepted.
