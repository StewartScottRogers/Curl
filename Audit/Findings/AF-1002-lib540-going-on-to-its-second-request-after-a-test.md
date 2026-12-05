---
id: AF-1002
title: Lib540 going on to its second request after a test timeout in the loop is not caught
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:LoopAsync-false:surviving-mutant
reproduction: mutation Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105:false
task: BL-6352
tasks: BL-6352
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1002 - Lib540 going on to its second request after a test timeout in the loop is not caught

## Summary

Medium finding from the quality auditor at `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105`: Lib540 going on to its second request after a test timeout in the loop is not caught.

## Evidence

Location: `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105`

In LoopAsync, 'if (!steps.AbortOnTestTimeout(clock)) { return false; }' mutated to 'return true;' survived. The caller then writes 'lib540: now we do the request again' and runs LoopAsync(1). RunAsync_HangsPastTheTimeout_Aborts trips the timeout inside PerformAndCheckTimeoutAsync and asserts only 'Assert.AreEqual((int)LibTestErrorCodes.RunsForever, result.ExitCode)', so no test reaches the check at line 105.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105:false -Member LoopAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

## Log

- 2026-12-04: filed proposed.
