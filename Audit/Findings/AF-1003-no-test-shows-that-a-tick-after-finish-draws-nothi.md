---
id: AF-1003
title: No test shows that a tick after Finish draws nothing
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:Finish-true:surviving-mutant
reproduction: mutation Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379:true
task: BL-6353
tasks: BL-6353
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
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

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (TransferProgressRecorder.cs:379:true, -Member Finish): the mutant at resolvedLine 390 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
