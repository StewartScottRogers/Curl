---
id: BL-6368
title: Fix AF-1018: BL-6033 was sent from Doing to Backlog twice, then split and deferred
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
# BL-6368 — Fix AF-1018: BL-6033 was sent from Doing to Backlog twice, then split and deferred

## Goal

The cause of the factory behaviour the audit office reported as AF-1018 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1018 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1018-bl-6033-was-sent-from-doing-to-backlog-twice-then.md`.

Location: `logs/DarkFactory-20261127-214850-L1.log:64`

Location: `logs/DarkFactory-20261127-214850-L1.log:64`

Claimed 11-26 12:32:34 (L13, sonnet) and requeued 12:47:34: it needed TcpConnector.cs, held by BL-6019 in Doing. Claimed again 11-28 01:06:48 (L1, opus), ran 95.7 min, moved to Backlog at 02:41:44 with the quality gate and fast suite left for an uncommitted fix, stashed 02:42:36, split into BL-6093 and BL-6094, Deferred 02:48:09. Run costs: $1.07 + $3.23 + $0.23 split. Causes: an overlapping claim, then a task too large for one run. BL-6093, which continues the stash, is Done.

Reproduction, from the finding:

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Measure-FactoryProcess.ps1 -Since 2026-11-25 -LogRoot Z:\repos\Curl.audit\20261204-141225\logs -CiRunsJson Z:\repos\Curl.audit\20261204-141225\logs\ci-runs.json; Select-String -Path Tasks\Deferred\BL-6033-*.md -Pattern 'Doing -> Backlog'
```

- Expected: No task is claimed 3 or more times or requeued twice.
- Actual: BL-6033 claims 2; two 'Doing -> Backlog' log lines (2026-11-26 and 2026-11-28).

The reproduction measures a frozen copy of the logs, which no fix can change, so this task's evidence is the same measurement run over the live logs written after the fix landed (ADR-0761). The finding closes only when a later re-audit by the process auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The claim's overlap check is shown not to have let BL-6033 start beside a task holding its files: at its claim (8c46c83830, 2026-11-26 12:32:28) its `touches` named only `Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs`, and BL-6019 in Doing held `Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs` and `Curl.Networking.UnitLibrary/TcpConnector.cs`, so the two did not overlap.
- [x] The second requeue and the split are shown to be ADR-1155's rule working, not a defect: the second run (2026-11-28, 327c8c0959) went back to Backlog for size and the shift split it into BL-6093 and BL-6094 (e7ee257b1a) instead of a third claim; no code change, so no build or test run applies.

## Notes

- First requeue: the run found it needed `TcpConnector.cs`, which its filed `touches` did not name, and waited on BL-6019 - the requeue path for an under-declared `touches`, by design. 9e50628ffd (BL-6050, 2026-11-26 19:42) split `TcpConnector.cs` into unit files and narrowed BL-6033's `touches` to them.
- The original criterion (the finding's measurement over live logs after a fix) does not apply: there is no code defect to fix, and since 2026-12-02 no factory shift runs to write such logs.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 0af990cf 5a54c27e.
- 2026-12-04: Doing -> Done. Closed with evidence: the claim did not overlap (touches named only EndPointReportingProtocolHandler.cs at 8c46c83830); the run widened touches, and the second requeue was split by ADR-1155 as designed
