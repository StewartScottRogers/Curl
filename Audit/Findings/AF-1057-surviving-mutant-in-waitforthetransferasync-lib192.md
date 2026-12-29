---
id: AF-1057
title: Surviving mutant in WaitForTheTransferAsync (Lib1925.cs:110): || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock)
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:WaitForTheTransferAsync-or:surviving-mutant
reproduction: mutation Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110:||
task: BL-6961
tasks: BL-6961
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: mechanical
closed-by: 2026-12-28_1510.md
---
# AF-1057 - Surviving mutant in WaitForTheTransferAsync (Lib1925.cs:110): || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock)

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110`: Surviving mutant in WaitForTheTransferAsync (Lib1925.cs:110): || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock). Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110`

Mutant || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock) survived every test in the twin .UnitTests project (seed 875604 sample). The loop's test-timeout abort decides when lib1925 gives up and what result code it ends with. With &&, the timeout check no longer ends the wait on its own, and no Lib1925 test drives the timeout path.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110:|| -Member WaitForTheTransferAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the -Site command: the mutant was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
