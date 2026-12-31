---
id: AF-1001
title: No fast test checks that only loopback connects on Windows lose their SYN retransmissions
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Networking.UnitLibrary/TcpDialer.cs:FailRefusedLoopbackAtOnce-or:surviving-mutant
reproduction: mutation Curl.Networking.UnitLibrary/TcpDialer.cs:315:||
task: BL-6351
tasks: BL-6351
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1001 - No fast test checks that only loopback connects on Windows lose their SYN retransmissions

## Summary

Medium finding from the quality auditor at `Curl.Networking.UnitLibrary/TcpDialer.cs:315`: No fast test checks that only loopback connects on Windows lose their SYN retransmissions.

## Evidence

Location: `Curl.Networking.UnitLibrary/TcpDialer.cs:315`

'if (!OperatingSystem.IsWindows() || !RefusesAtOnceOnWindows(endPoint.Address)) { return; }' mutated to '&&' survived. With the mutant every Windows connect, not only loopback, gets SIO_TCP_INITIAL_RTO with no retransmissions, and off Windows a loopback connect calls the Windows-only IOControl. The method is [ExcludeFromCodeCoverage] as a thin socket adapter, so no unit test reaches this decision.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Networking.UnitLibrary/TcpDialer.cs:315:|| -Member FailRefusedLoopbackAtOnce -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: outcome killed
- Actual: outcome survived

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | not re-audited | Ran the -Site command (TcpDialer.cs:315:||, -Member FailRefusedLoopbackAtOnce): outcome site-missing; not re-audited.
- 2026-12-28 | 2026-12-28_1510.md | not re-audited | Ran the -Site command: outcome site-missing, because the code has moved. Not re-audited.
- 2026-12-30 | 2026-12-30_1323.md | not re-audited | Ran the -Site command: site-missing. FailRefusedLoopbackAtOnce in TcpDialer.cs no longer holds a `||`. An extra run at line 363 (RefusesAtOnceOnWindows) was killed, but that is a different site.

## Log

- 2026-12-04: filed proposed.
