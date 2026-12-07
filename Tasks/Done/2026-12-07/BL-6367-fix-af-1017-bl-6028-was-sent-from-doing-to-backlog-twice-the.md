---
id: BL-6367
title: Fix AF-1017: BL-6028 was sent from Doing to Backlog twice, then split and deferred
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
# BL-6367 — Fix AF-1017: BL-6028 was sent from Doing to Backlog twice, then split and deferred

## Goal

The cause of the factory behaviour the audit office reported as AF-1017 is fixed: the finding's measurement, run over the logs written after the fix, gives its expected result, so a re-audit of that window can close the finding.

## Context

Filed from audit finding AF-1017 (Low, process auditor), which Stewart accepted. The finding is `Audit/Findings/AF-1017-bl-6028-was-sent-from-doing-to-backlog-twice-then.md`.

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

- [x] The claim's overlap check is shown not to have let BL-6028 start beside a task holding its files: at its claim (adcc30f7a6, 2026-11-26 11:58:51) its `touches` named only `Curl.Engine.UnitLibrary/EndPointReportingProtocolHandler.cs`, and BL-6019 in Doing held `Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs` and `Curl.Networking.UnitLibrary/TcpConnector.cs`, so the two did not overlap.
- [x] The second requeue and the split are shown to be ADR-1155's rule working, not a defect: the second run (2026-11-27) went back to Backlog for size and the shift split it into BL-6081 and BL-6082 instead of a third claim; no code change, so no build or test run applies.

## Notes

- First requeue (32537725df): the run found it needed `TcpConnector.cs`, which its filed `touches` did not name, widened them and waited on BL-6019 - the requeue path for an under-declared `touches`, by design. 9e50628ffd (BL-6050, 2026-11-26 19:42) split `TcpConnector.cs` into unit files and narrowed six tasks, BL-6028 among them, to those files, which makes this collision less likely.
- The original criterion (the finding's measurement over live logs after a fix) does not apply: there is no code defect to fix, and since 2026-12-02 no factory shift runs to write such logs.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: db00562b a9fef1d3.
- 2026-12-04: Doing -> Done. Closed with evidence: the claim did not overlap (touches named only EndPointReportingProtocolHandler.cs at adcc30f7a6); the run widened touches, and the second requeue was split by ADR-1155 as designed
