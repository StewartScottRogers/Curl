---
id: BL-7577
title: Fix AF-1103: CI run 51450642650 (80177280) has no task or commit naming it; red for 65.7 minutes
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-28
completed:
---
# BL-7577 — Fix AF-1103: CI run 51450642650 (80177280) has no task or commit naming it; red for 65.7 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1103 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1103 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1103-ci-run-51450642650-80177280-has-no-task-or-commit.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run ended 2026-12-23T22:44:10Z. No task file or commit message names run 51450642650 or sha 80177280. Commits in the following 70 minutes are ordinary backlog fixes and task closures, none mentioning a CI failure. Next green 51458264845; spell ends 23:49:53Z. The failing test is not identified.

Reproduction, from the finding:

Run from the repository root:

```powershell
git log --all --oneline --grep=51450642650; git log --all --oneline --grep=80177280; Get-ChildItem Tasks -Recurse -Filter *.md | Select-String -Pattern '51450642650|80177280'
```

- Expected: A task or commit filed by 2026-12-23T23:14Z naming the failure.
- Actual: No match.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-28: Created.
