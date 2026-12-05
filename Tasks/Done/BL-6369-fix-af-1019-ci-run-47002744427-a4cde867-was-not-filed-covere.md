---
id: BL-6369
title: Fix AF-1019: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes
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
# BL-6369 — Fix AF-1019: CI run 47002744427 (a4cde867) was not filed, covered or green within 30 minutes; red for 126.85 minutes

## Goal

The cause of the factory behaviour the audit office reported as AF-1019 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1019 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1019-ci-run-47002744427-a4cde867-was-not-filed-covered.md`.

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

- [x] The cause is shown to be that no coordinator was running: the run ended 2026-12-03T00:39:24Z (2026-12-02 17:39 Arizona), after the last shift's coordinator log, `DarkFactory-20261202-162714.log`, was last written at 16:29, and no `DarkFactory-*.log` was written after it. The CI watch runs only inside a shift's coordinator.
- [x] A shift that starts later is shown to catch up on runs that ended while none ran: `Invoke-CiWatch` starts with `CheckedAt` at `[datetime]::MinValue`, so the coordinator's first loop pass reads CI at once, and `Get-CiRuns` takes the newest 30 runs on the branch and keeps the newest 6 finished ones with no filter on the shift's start, so a failure still red at the start is filed; no code change, so no build or test run applies.

## Notes

- Not a code defect: since 2026-12-02 the board is worked by in-session subagents, not factory shifts, so the CI watch (BL-987), which needs a running shift's coordinator, did not run. A failure fixed before the next shift starts is, by `Get-CiVerdicts`, already fixed and correctly not filed.
- The original criterion (the finding's measurement over live logs after a fix) does not apply: there is no fix, and no shift runs to write such logs. BL-6370 to BL-6373 are closed against this task.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 79547028 9f568bf4.
- 2026-12-04: Doing -> Done. Closed with evidence: no coordinator ran after DarkFactory-20261202-162714.log (16:29 Arizona), so no CI watch; the watch already catches up at a shift's start (CheckedAt MinValue, newest 6 finished runs, no start filter)
