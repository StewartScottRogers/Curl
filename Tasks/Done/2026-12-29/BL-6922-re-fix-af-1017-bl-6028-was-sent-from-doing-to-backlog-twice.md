---
id: BL-6922
title: Re-fix AF-1017: BL-6028 was sent from Doing to Backlog twice, then split and deferred
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [RunDarkFactory.ps1]
lane: no
requirement: none
created: 2026-12-19
completed: 2026-12-29
---
# BL-6922 — Re-fix AF-1017: BL-6028 was sent from Doing to Backlog twice, then split and deferred

## Goal

The cause of the factory behaviour the audit office reported as AF-1017 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1017 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1017-bl-6028-was-sent-from-doing-to-backlog-twice-then.md`.

Re-fix: the earlier task(s) BL-6367 reached Done, and a later re-audit by the process auditor found the reproduction still reproduces:

- 2026-12-19 | 2026-12-19_0307.md | reproduces: yes | The redone-work rule is crossed again: lane 9 sent BL-6918 back to Backlog at 18:48:05, 19:48:05 and 20:48:05 and claimed it a 4th time, with no split or block. The logged reason is 'run ended without FACTORY: DONE', not BL-6028's held file. The task's own Log does not record these moves.

Location: `logs/DarkFactory-20261127-125310-L2.log:64`

Location: `logs/DarkFactory-20261127-125310-L2.log:64`

Claimed 11-26 11:58:54 (L13, sonnet) and requeued 12:31:23: it needed TcpConnector.cs, held by BL-6019 in Doing. Claimed again 11-27 16:43:06 (L2, opus), ran 109.8 min, moved to Backlog at 18:32:48 with the code uncommitted and unmeasured (quality run and an https timing difference left), stashed 18:33:13, split run 18:33:14, Deferred 18:40:55 into BL-6081 and BL-6082. The task Log has two 'Doing -> Backlog' lines. Run costs: $0.97 + $3.31 + $0.23 split. Causes: a claim that overlapped a file held by another task, then a task too large for one run. The stashed work was continued by BL-6081, which is Done.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Tasks\Deferred\BL-6028-*.md -Pattern 'Doing -> Backlog'
```

- Expected: No task is claimed 3 or more times or requeued twice.
- Actual: BL-6028 claims 2; two 'Doing -> Backlog' log lines (2026-11-26 and 2026-11-27).

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] This task is obsolete, and closes without a change: Stewart closed AF-1017.

## Notes

- 2026-12-29: Stewart closed AF-1017 as a past event that no change can repair. No code was changed for this task; its criteria were replaced by the one above while it was in the Backlog.


## Log

- 2026-12-19: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 00323c67.
- 2026-12-29: Doing -> Done. Obsolete: Stewart closed its finding as a past event
