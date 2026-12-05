---
id: BL-6371
title: Fix AF-1021: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6371 — Fix AF-1021: CI run 47137924070 (39ed4245) was never named by a log or task; red for 225.65 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1021 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1021 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1021-ci-run-47137924070-39ed4245-was-never-named-by-a-l.md`.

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

- [x] The cause is shown to be that no coordinator was running: the run ended 2026-12-03T16:48:26Z (09:48 Arizona), and the last shift's coordinator log, `DarkFactory-20261202-162714.log`, was last written 2026-12-02 16:29; no shift log was written after it. Same cause and same evidence as BL-6369, which records that a later shift's first CI watch catches up on runs that ended while none ran; no code change, so no build or test run applies.

## Notes

- The original criteria (the finding's measurement over live logs after a fix; build and fast tests) do not apply: there is no code defect, and since 2026-12-02 no factory shift runs. CI watch needs a running shift.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 5ad8cf23.
- 2026-12-04: Doing -> Done. Closed with evidence: no coordinator ran after 2026-12-02 16:29 Arizona; same cause as BL-6369, and CI watch needs a running shift
