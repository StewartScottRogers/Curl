---
id: BL-6927
title: Re-fix AF-1022: CI run 47201107878 (f2dd73c3) was not filed or green within 30 minutes; red for 211.12 minutes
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
# BL-6927 — Re-fix AF-1022: CI run 47201107878 (f2dd73c3) was not filed or green within 30 minutes; red for 211.12 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1022 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1022 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1022-ci-run-47201107878-f2dd73c3-was-not-filed-or-green.md`.

Re-fix: the earlier task(s) BL-6372 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50461287509 was not filed or green within 30 minutes (65.5 to file, 91.2 to green).

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T21:22:51Z. No coordinator log, task file or commit names it or the later failed runs 47201747993 and 47224311262. The first CI-failure task to appear in git afterwards, the Lib2095 quality-gate fix (b1d06b8c83, 23:16:03Z, later renumbered BL-6342), arrived already Done 113 minutes later and names no run. Green again 2026-12-04T00:53:58Z.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47201107878; git log f039550068 --grep=47201107878 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 211.12 min, runId 47201107878; no log line, task or commit names it.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
