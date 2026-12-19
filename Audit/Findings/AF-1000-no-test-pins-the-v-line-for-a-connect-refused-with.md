---
id: AF-1000
title: No test pins the -v line for a CONNECT refused with status 400 under -f; statusCode < 400 can become <= 400
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:ReportRefusal-lt:surviving-mutant
reproduction: mutation Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28:<
task: BL-6350
tasks: BL-6350
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-19
closed-how: mechanical
closed-by: 2026-12-19_0307.md
---
# AF-1000 - No test pins the -v line for a CONNECT refused with status 400 under -f; statusCode < 400 can become <= 400

## Summary

High finding from the quality auditor at `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28`: No test pins the -v line for a CONNECT refused with status 400 under -f; statusCode < 400 can become <= 400.

## Evidence

Location: `Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28`

ReportRefusal: 'if (!target.FailsOnHttpErrorStatus || statusCode < 400) { target.Events.ReportInfo(refused); } else if (!authenticationProblem) { ReportInfo($"The requested URL returned error: {statusCode}"); }'. Mutating '<' to '<=' survived the whole Curl.Networking.UnitTests run (seed 554158): with -f and a 400 CONNECT reply the mutant writes 'CONNECT tunnel failed, response 400' where curl writes 'The requested URL returned error: 400', so stderr bytes change and no test covers the 400 boundary.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs:28:< -Member ReportRefusal -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the -Site command (TcpConnector.ProxyTunnelFailure.cs:28:<, -Member ReportRefusal): the mutant at resolvedLine 28 was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-04: filed proposed.
- 2026-12-19: accepted -> closed. Re-audit 2026-12-19_0307.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
