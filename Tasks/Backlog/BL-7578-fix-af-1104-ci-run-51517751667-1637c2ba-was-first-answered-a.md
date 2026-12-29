---
id: BL-7578
title: Fix AF-1104: CI run 51517751667 (1637c2ba) was first answered about 43 minutes after it ended; red for 84.5 minutes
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
# BL-7578 — Fix AF-1104: CI run 51517751667 (1637c2ba) was first answered about 43 minutes after it ended; red for 84.5 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1104 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1104 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1104-ci-run-51517751667-1637c2ba-was-first-answered-abo.md`.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run ended 2026-12-24T06:14:25Z. BL-7146's notes say Linux CI runs 51517751667 and 51522980385 failed one row of ConnectMultiplexedAsync_WithCaNativeOnTheWindowsBuild_... (--cacert <other> --capath). The fix 9a23eebc31 is dated 2026-12-23T23:57:21-07:00 (06:57:21Z), 43 minutes later, and says the row 'failed on every Linux run'. The second run 51522980385 failed on the same row in the meantime. Spell 06:14:25Z to 07:38:55Z; BL-7295 (test1173 timeout, run 51531539902) extended it.

Reproduction, from the finding:

Run from the repository root:

```powershell
git log -1 --format='%h %cI %s' 9a23eebc31; Select-String -Path Tasks/Done/2026-12-24/BL-7146-*.md -Pattern 51517751667; Select-String -Path ..\logs\ci-runs.json -Pattern 51517751667
```

- Expected: A task or fix naming the failure by 2026-12-24T06:44Z.
- Actual: First fix 9a23eebc31 at 2026-12-24T06:57:21Z.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-28: Created.
