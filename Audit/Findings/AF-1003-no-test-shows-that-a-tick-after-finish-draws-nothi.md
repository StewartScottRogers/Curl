---
id: AF-1003
title: No test shows that a tick after Finish draws nothing
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:Finish-true:surviving-mutant
reproduction: mutation Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379:true
task: BL-6353
tasks: BL-6353
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1003 - No test shows that a tick after Finish draws nothing

## Summary

Medium finding from the quality auditor at `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379`: No test shows that a tick after Finish draws nothing.

## Evidence

Location: `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379`

Finish sets 'finished = true;' under the gate, and the ticker path checks 'if (finished || !IsDrawingLive)' (line 281). Mutating it to 'finished = false;' survived, so a tick that was already waiting on the gate when Finish ran can draw another meter frame after the done draws, and no test notices.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379:true -Member Finish -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

## Log

- 2026-12-04: filed proposed.
