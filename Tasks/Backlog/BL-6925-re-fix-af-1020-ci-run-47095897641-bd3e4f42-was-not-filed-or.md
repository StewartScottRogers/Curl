---
id: BL-6925
title: Re-fix AF-1020: CI run 47095897641 (bd3e4f42) was not filed or green within 30 minutes; red for 196.7 minutes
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
# BL-6925 — Re-fix AF-1020: CI run 47095897641 (bd3e4f42) was not filed or green within 30 minutes; red for 196.7 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1020 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1020 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1020-ci-run-47095897641-bd3e4f42-was-not-filed-or-green.md`.

Re-fix: the earlier task(s) BL-6370 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50461287509 was filed after 65.5 minutes (BL-6921) and green after 91.2.

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T11:44:38Z. No coordinator log, task file or commit names it. The first CI-failure task after it is BL-6297 (c0ea7c4d9e, 13:01:58Z, naming runs 47104133200 and 47105785614, first failing commit 5c830a14e4), 77 minutes later. Runs 47098739173, 47101193933, 47107702368, 47111584714 and 47116678386 also failed in the spell. Green again 15:01:20Z. The failing test of run 47095897641 itself was not established.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47095897641; git log f039550068 --grep=47095897641 --oneline
```

- Expected: Filed, covered or green within 30 minutes of the run ending.
- Actual: Spell 196.7 min, runId 47095897641; no log line or commit names it; first CI-failure filing 77 minutes after it ended.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
