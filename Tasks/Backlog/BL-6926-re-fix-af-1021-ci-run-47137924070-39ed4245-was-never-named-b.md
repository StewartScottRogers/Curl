---
id: BL-6926
title: Re-fix AF-1021: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes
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
# BL-6926 — Re-fix AF-1021: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1021 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1021 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1021-ci-run-47137924070-39ed4245-was-never-named-by-a-l.md`.

Re-fix: the earlier task(s) BL-6371 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, runs 50449939945 and 50451336496 are named by no log, task or commit; green came 55.4 and 33.9 minutes after they ended.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T16:48:26Z. No coordinator log, task file or commit names it or the later failed run 47161986043. The nearest filing, BL-6300 (0351d9e7d2, 17:24:14Z, 36 minutes later), is a follow-up of BL-6283 and names no run. Green again 20:34:05Z. The failing test was not established.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47137924070; git log f039550068 --grep=47137924070 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 225.65 min, runId 47137924070; no log line, task or commit names it.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
