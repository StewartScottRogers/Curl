---
id: AF-0979
title: Surviving mutant: after an aborted perform the easy handle can keep Digest as still available (?? false -> ?? true)
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:KeepHandleStateOf-false:surviving-mutant
reproduction: mutation Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:134:false
task: BL-5776
tasks: BL-5776
found: 2026-11-22
found-at: fdfc7d13ff07752cdeb7bf999a56dd653660b7a2
scorecard: 2026-11-22_1351.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-0979 - Surviving mutant: after an aborted perform the easy handle can keep Digest as still available (?? false -> ?? true)

## Summary

Medium finding from the quality auditor at `Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:134`: Surviving mutant: after an aborted perform the easy handle can keep Digest as still available (?? false -> ?? true).

## Evidence

Location: `Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:134`

Invoke-MutationTest -Library Curl.Engine.UnitLibrary -MaxMutants 40 -Seed 891023 (3 tests that already fail left out): survived. Mutated 'keptDigestStaysAvailable = result?.Report?.DigestStaysAvailable ?? false;' to '?? true'. After a perform that was aborted, or that returned no report, the handle would treat the kept Digest challenge as reusable, so the next perform on the handle could answer it again. That decides whether an Authorization header is sent. No test covers the null-result or null-report case.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:134:false -Member KeepHandleStateOf -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-11-22 | 2026-11-22_1817.md | not re-audited | Not re-audited. The -Site command found no ?? false left at line 134: the code was refactored, and KeepHandleStateOf now calls DigestStaysAvailableAfter(result). The nearest ?? false it found (resolved line 152, in another member) was killed, which says nothing about this mutant.
- 2026-11-25 | 2026-11-25_1306.md | not re-audited | Ran the -Site command: outcome site-missing. ManagedEasyTransfer.Parsed.cs:134 now lies in FollowFinishingMeterAsync; no '?? false' site in KeepHandleStateOf near it. Not re-audited.
- 2026-12-04 | 2026-12-04_1412.md | not re-audited | -Site Curl.Engine.UnitLibrary/ManagedEasyTransfer.Parsed.cs:134:false -Member KeepHandleStateOf gave outcome site-missing: the 'false' moved into the new helper DigestStaysAvailableAfter ('result?.Report?.DigestStaysAvailable ?? false'), so KeepHandleStateOf holds no 'false' site. Not re-audited.
- 2026-12-19 | 2026-12-19_0307.md | not re-audited | Ran the -Site command (ManagedEasyTransfer.Parsed.cs:134:false, -Member KeepHandleStateOf): outcome site-missing; not re-audited.
- 2026-12-28 | 2026-12-28_1510.md | not re-audited | Ran the -Site command: outcome site-missing, because the code has moved. Not re-audited.
- 2026-12-30 | 2026-12-30_1323.md | not re-audited | Ran the -Site command: site-missing. KeepHandleStateOf in ManagedEasyTransfer.Parsed.cs no longer holds a `false`.

## Log

- 2026-11-22: filed proposed.
