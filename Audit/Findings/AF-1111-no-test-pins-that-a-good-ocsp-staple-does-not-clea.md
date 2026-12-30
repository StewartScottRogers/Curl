---
id: AF-1111
title: No test pins that a good OCSP staple does not clear a chain error that carries no status
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:HasOnlyRevocationStatusAGoodStapleAnswers-gt:surviving-mutant
reproduction: mutation Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752:>
task: BL-7653
tasks: BL-7653
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1111 - No test pins that a good OCSP staple does not clear a chain error that carries no status

## Summary

Medium finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752`: No test pins that a good OCSP staple does not clear a chain error that carries no status.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752`

`chainStatus.Length > 0` survives as `>= 0`. With an empty status list the `All(...)` that follows is true, so a good staple would remove RemoteCertificateChainErrors although nothing says the fault was a revocation status. That guard is what makes this certificate decision refuse when the reason is unknown, and no test covers it. Medium, because I did not establish that a real handshake reports a chain error with no status.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752:> -Member HasOnlyRevocationStatusAGoodStapleAnswers -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
