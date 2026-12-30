---
id: AF-1113
title: No test checks that Lib2453 stops after a wrong unread-completion count
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:ExpectTransfersDone-false:surviving-mutant
reproduction: mutation Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142:false
task: BL-7655
tasks: BL-7655
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1113 - No test checks that Lib2453 stops after a wrong unread-completion count

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142`: No test checks that Lib2453 stops after a wrong unread-completion count.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142`

The `return false;` after `Expected {expected} unread completion messages` survives as `return true;`. The port then carries on with the add, the transfer and the removal instead of stopping. Run_WhenACountIsWrong_SaysSoAndEndsFailure checks the exit code and the message, which stay the same, and never checks which later calls were made.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142:false -Member ExpectTransfersDone -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
