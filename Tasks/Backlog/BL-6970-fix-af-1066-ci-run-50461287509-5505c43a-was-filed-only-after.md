---
id: BL-6970
title: Fix AF-1066: CI run 50461287509 (5505c43a) was filed only after 65.5 minutes; red for 91.23 minutes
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
# BL-6970 — Fix AF-1066: CI run 50461287509 (5505c43a) was filed only after 65.5 minutes; red for 91.23 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1066 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1066 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1066-ci-run-50461287509-5505c43a-was-filed-only-after-6.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run ended 2026-12-19T08:04:40Z. The first task for the spell, BL-6921, was added at 09:10:12Z (eea862b906) and names the later run 50466553381: the Cgr223 test pinned one OpenSSL version's error code, introduced by 86327b7f98, which 5505c43a contains. Green came at 09:35:54Z (50469724742). That the first run failed on the same test is inferred from ancestry, not read from its job log.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-12-18 -LogRoot Z:\repos\Curl.audit\20261219-030737\logs -CiRunsJson Z:\repos\Curl.audit\20261219-030737\logs\ci-runs.json; git log --diff-filter=A --format='%h %cI' -- 'Tasks/*/BL-6921-*'
```

- Expected: Filed or green by 08:34:40Z.
- Actual: BL-6921 added 2026-12-19T02:10:12-07:00 (09:10:12Z); spell of 91.23 minutes.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
