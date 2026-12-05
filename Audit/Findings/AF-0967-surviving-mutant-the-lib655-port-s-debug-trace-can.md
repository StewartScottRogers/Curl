---
id: AF-0967
title: Surviving mutant: the lib655 port's debug trace can dump with the hex column (noHex true -> false)
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-04_1412.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:TestAsync-true:surviving-mutant
reproduction: mutation Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:46:true
task: BL-5985
tasks: BL-5738, BL-5985
found: 2026-11-22
found-at: 9f9f37761162551e34c06d99ea4c7ebfb0168e83
scorecard: 2026-11-22_0210.md
duplicate-of:
closed: 2026-12-04
closed-how: mechanical
closed-by: 2026-12-04_1412.md
---
# AF-0967 - Surviving mutant: the lib655 port's debug trace can dump with the hex column (noHex true -> false)

## Summary

Medium finding from the quality auditor at `Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:46`: Surviving mutant: the lib655 port's debug trace can dump with the hex column (noHex true -> false).

## Evidence

Location: `Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:46`

Seeded sample (seed 51850, -MaxMutants 40): the mutant at Lib655.cs:46 operator 'true' survived. Original: 'var trace = new LibTestDebugTrace(context.StandardError, timeProvider, traceTime: true, noHex: true);'; mutated: 'noHex: false'. upstream's lib655 traces without the hex column, so the port's standard error bytes would differ from the case's expected output, and no Lib655 unit test pins the trace format. This is the same gap AF-0952 records for Lib3033.cs:59, which still survives this audit.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:46:true -Member TestAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed: a test pins lib655's trace lines without the hex column
- Actual: outcome survived

## Re-audits

- 2026-11-22 | 2026-11-22_1351.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: survived at resolved line 46. As with AF-0952, the line reads traceTime: true, noHex: true, and the tool flipped the first 'true' (traceTime). No test pins lib655's trace format. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-11-22 | 2026-11-22_1817.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command (Lib655.cs:46:true): survived. Same caveat as AF-0952: the line's first 'true' is traceTime: true -> false, which survived; the noHex mutant the title names was not run. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-11-25 | 2026-11-25_1306.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: Lib655.cs line 46, 'traceTime: true' -> 'traceTime: false' (first 'true' on the line), outcome survived. As with AF-0952 the operator hits traceTime, not noHex. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-12-04 | 2026-12-04_1412.md | reproduces: no | -Site Curl.Conformance.LibTest.UnitLibrary/Lib655.cs:46:true resolved to line 46 (traceTime: true -> false) and the mutant was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-11-22: filed proposed.
- 2026-12-04: accepted -> closed. Re-audit 2026-12-04_1412.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
