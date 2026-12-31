---
id: AF-1062
title: Find-AdrNumberMismatches.ps1 says exit values come from CurlExitCode.cs in the tree, but its depth-2 search no longer finds the file, so two of its three checks never fire
auditor: truthfulness
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-28_1510.md, 2026-12-30_1323.md).
key: truthfulness:Audit/Tools/Find-AdrNumberMismatches.ps1:Get-ExitCodeValues:false-statement
reproduction: none
task: BL-6966
tasks: BL-6966
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-30
closed-how: consecutive
closed-by: 2026-12-28_1510.md, 2026-12-30_1323.md
---
# AF-1062 - Find-AdrNumberMismatches.ps1 says exit values come from CurlExitCode.cs in the tree, but its depth-2 search no longer finds the file, so two of its three checks never fire

## Summary

High finding from the truthfulness auditor at `Audit/Tools/Find-AdrNumberMismatches.ps1:59`: Find-AdrNumberMismatches.ps1 says exit values come from CurlExitCode.cs in the tree, but its depth-2 search no longer finds the file, so two of its three checks never fire. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Audit/Tools/Find-AdrNumberMismatches.ps1:59`

Help line 13: 'The value comes from CurlExitCode.cs in the tree'. Line 59: 'Get-ChildItem -LiteralPath $Tree -Recurse -Depth 2 -Filter 'CurlExitCode.cs''. Since the nested layout (ADR-1540) the file is Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlExitCode.cs, three folders below the root, so the scan reports 'exitCodesKnown': 0. With no values, exit-name-mismatch and exit-not-in-code never fire, and it printed only 29 title-exit-mismatch candidates. A copy in the scratch folder with only -Depth 4 changed found 87 exit codes and 35 exit-not-in-code candidates more. An auditor that trusts the output reads every ADR as clean of those two checks.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Find-AdrNumberMismatches.ps1 -Root . -OutFile $env:TEMP/adr-numbers.json; (Get-Content $env:TEMP/adr-numbers.json -Raw | ConvertFrom-Json).exitCodesKnown
```

- Expected: 87 (the members of Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlExitCode.cs)
- Actual: 0

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Find-AdrNumberMismatches.ps1, with its output sent to the scratch folder, reports exitCodesKnown 87 over 1895 ADRs. Both the exit-not-in-code and title-exit-mismatch checks produce candidates (44 and 37).
- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Find-AdrNumberMismatches.ps1 now reports exitCodesKnown = 87.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: a second consecutive re-audit by its own auditor found the reproduction no longer reproduces (2026-12-28_1510.md, 2026-12-30_1323.md).
