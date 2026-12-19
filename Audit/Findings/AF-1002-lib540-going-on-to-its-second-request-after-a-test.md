---
id: AF-1002
title: Lib540 going on to its second request after a test timeout in the loop is not caught
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:LoopAsync-false:surviving-mutant
reproduction: mutation Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105:false
task: BL-6352
tasks: BL-6352
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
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

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (Lib540.cs:105:false, -Member LoopAsync): the mutant at line 105 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
