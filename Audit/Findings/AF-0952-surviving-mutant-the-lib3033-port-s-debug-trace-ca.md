---
id: AF-0952
title: Surviving mutant: the lib3033 port's debug trace can dump with the hex column (noHex true -> false)
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-04_1412.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:TestAsync-true:surviving-mutant
reproduction: mutation Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:59:true
task: BL-5984
tasks: BL-5721, BL-5731, BL-5984
found: 2026-11-21
found-at: 8d41979abc77036a1cf5ff183027379b16dc1eea
scorecard: 2026-11-21_1740.md
duplicate-of:
closed: 2026-12-04
closed-how: mechanical
closed-by: 2026-12-04_1412.md
---
# AF-0952 - Surviving mutant: the lib3033 port's debug trace can dump with the hex column (noHex true -> false)

## Summary

High finding from the quality auditor at `Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:59`: Surviving mutant: the lib3033 port's debug trace can dump with the hex column (noHex true -> false). Reported by an auditor flagged unreliable in 2026-11-21_1740.md.

## Evidence

Location: `Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:59`

Line 59: var trace = new LibTestDebugTrace(context.StandardError, timeProvider, traceTime: true, noHex: true); mutated to noHex: false survived the whole Curl.Conformance.LibTest.UnitTests run. LibTestDebugTrace.DebugDump (LibTestDebugTrace.cs:58-63) writes 16-byte rows with a hex column instead of 64-byte text rows when noHex is false, so the port's stderr bytes change and no test pins lib3033's trace output.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:59:true -Member TestAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-11-22 | 2026-11-22_0210.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: resolvedLine 59, outcome survived. Line 59 is still 'var trace = new LibTestDebugTrace(context.StandardError, timeProvider, traceTime: true, noHex: true);' and no test pins the trace format. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-11-22 | 2026-11-22_1351.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: survived at resolved line 59. Note: the line now reads traceTime: true, noHex: true, so the tool mutated the line's first 'true' (traceTime -> false). Either flip survives, because no test pins lib3033's trace format. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-11-22 | 2026-11-22_1817.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command (Lib3033.cs:59:true): survived. The site picks the line's first 'true', which is traceTime: true -> false, not the noHex true -> false the title names, so the noHex mutant was not run. The traceTime mutant on the same line also survives. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-11-25 | 2026-11-25_1306.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: line 59, 'traceTime: true, noHex: true' -> 'traceTime: false, noHex: true', outcome survived. The ':true' operator changes the line's first 'true' (traceTime), not the noHex the title names; the reproduction as written still survives. Runner's targeted mutation rerun on the clean audited commit: survived.
- 2026-12-04 | 2026-12-04_1412.md | reproduces: no | -Site Curl.Conformance.LibTest.UnitLibrary/Lib3033.cs:59:true resolved to line 59 (traceTime: true -> false) and the mutant was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-11-21: filed proposed.
- 2026-12-04: accepted -> closed. Re-audit 2026-12-04_1412.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
