---
id: AF-1087
title: Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:IsTimerUnchanged-gt:surviving-mutant
reproduction: mutation Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53:>
task: BL-7646
tasks: BL-7564, BL-7646
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1087 - Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0

## Summary

Medium finding from the quality auditor at `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53`: Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0.

## Evidence

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53`

The method decides whether the application's timer callback is told again. With the mutant, a new positive timer due within 1 ms of an already told timer of 0 counts as unchanged, so the callback is not told of it. An application driven by that callback whose 0 timer has already fired could then have no timer set. No test covers a move from 0 to a timer due at almost the same time.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53:> -Member IsTimerUnchanged -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: survived (ManagedMultiTransfer.Timer.cs:53 `>`, IsTimerUnchanged; `timer > 0` changed to `timer >= 0`). Runner's targeted mutation rerun on the clean audited commit: survived.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
