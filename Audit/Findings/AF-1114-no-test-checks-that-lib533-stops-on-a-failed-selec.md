---
id: AF-1114
title: No test checks that Lib533 stops on a failed select or on the test timeout alone
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:TransferBothAsync-or:surviving-mutant
reproduction: mutation Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70:||
task: BL-7656
tasks: BL-7656
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1114 - No test checks that Lib533 stops on a failed select or on the test timeout alone

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70`: No test checks that Lib533 stops on a failed select or on the test timeout alone.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70`

`if (!await steps.SelectTestAsync(...) || !steps.AbortOnTestTimeout(clock))` survives with `&&`. The loop then stops only when the select failed and the timeout passed together: a failed select goes on, and a transfer that hangs with working selects never reaches its timeout guard.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70:|| -Member TransferBothAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
