---
id: AF-1058
title: Surviving mutant in WaitTurnAsync (Lib2032.cs:223): return false; -> return true;
auditor: quality
severity: Medium
status: proposed
reason:
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:WaitTurnAsync-false:surviving-mutant
reproduction: mutation Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223:false
task: none
tasks:
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1058 - Surviving mutant in WaitTurnAsync (Lib2032.cs:223): return false; -> return true;

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223`: Surviving mutant in WaitTurnAsync (Lib2032.cs:223): return false; -> return true;. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223`

Mutant return false; -> return true; survived every test in the twin .UnitTests project (seed 875604 sample). When MultiTimeout fails, WaitTurnAsync should stop lib2032 so it ends with the failure code. Returning true carries on as though the wait succeeded, and no test makes MultiTimeout fail.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223:false -Member WaitTurnAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-19: filed proposed.
