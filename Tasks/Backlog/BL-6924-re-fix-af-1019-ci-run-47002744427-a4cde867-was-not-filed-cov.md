---
id: BL-6924
title: Re-fix AF-1019: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes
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
# BL-6924 — Re-fix AF-1019: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1019 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1019 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1019-ci-run-47002744427-a4cde867-was-not-filed-covered.md`.

Re-fix: the earlier task(s) BL-6369 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | In this window, run 50418392123 was not filed, covered or green within 30 minutes (green after 152.7).

Location: `logs/ci-runs.json`

Location: `logs/ci-runs.json`

The run failed, ending 2026-12-03T00:39:24Z. No coordinator log names it (the last coordinator log stops 12-02 16:29 local, 23:29Z), and no task or commit names it. The first CI-fix filing after it is a126abc35c at 01:33:25Z (BL-6268 to BL-6271, from run 47009954043), 54 minutes later. Later failed runs in the spell: 47005052705, 47006470709, 47009954043 and 47011388318. Green again 02:46:15Z. The failing test of run 47002744427 was not established.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Z:\repos\Curl.audit\20261204-141225\logs\DarkFactory-*.log -Pattern 47002744427; git log f039550068 --grep=47002744427 --oneline
```

- Expected: Each failed run is filed, covered by a live task or followed by a green run within 30 minutes of ending.
- Actual: Spell from 2026-12-03T00:39:24Z, 126.85 min, runId 47002744427; no log line or commit names the run; first filing 54 minutes after it ended.

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's measurement, run over the live logs written after the fix landed (`-LogRoot` the repository's `.logs` folder, `-CiRunsJson` a fresh `gh run list --workflow CI --branch work/dark-factory --json databaseId,status,conclusion,headSha,createdAt,updatedAt --limit 500`, counting only trace lines and CI runs from the fix's landing time), gives the finding's expected result; Notes name the fix, its landing time, the window and the numbers. If no factory shift has run since the fix, the task waits in Backlog.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
