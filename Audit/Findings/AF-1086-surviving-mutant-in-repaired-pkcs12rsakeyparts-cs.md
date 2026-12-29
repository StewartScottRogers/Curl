---
id: AF-1086
title: Surviving mutant in Repaired (Pkcs12RsaKeyParts.cs:53): primes.P - 1 -> primes.P + 1
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:Repaired-minus1:surviving-mutant
reproduction: mutation Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:53:-1
task: BL-7565
tasks: BL-7565
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1086 - Surviving mutant in Repaired (Pkcs12RsaKeyParts.cs:53): primes.P - 1 -> primes.P + 1

## Summary

Medium finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:53`: Surviving mutant in Repaired (Pkcs12RsaKeyParts.cs:53): primes.P - 1 -> primes.P + 1.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:53`

The mutant computes a wrong private exponent and wrong CRT parts for a repaired PKCS#12 RSA key, the values this class exists to compute. AWrongPartThatTheOthersGive_IsUsed still passed on Windows because it checks only that the loaded key signs correctly; the likely reason is that Windows recomputes those parts from the primes on import. No test compares the repaired parts themselves. The same test may kill the mutant on Linux, which was not run.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12RsaKeyParts.cs:53:-1 -Member Repaired -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
