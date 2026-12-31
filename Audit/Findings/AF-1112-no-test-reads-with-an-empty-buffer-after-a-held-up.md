---
id: AF-1112
title: No test reads with an empty buffer after a held-up write was reset
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:ThrowWhenTheEndIsAResetAHeldUpWriteWasToldOf-gt:surviving-mutant
reproduction: mutation Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186:>
task: BL-7654
tasks: BL-7654
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1112 - No test reads with an empty buffer after a held-up write was reset

## Summary

Medium finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186`: No test reads with an empty buffer after a held-up write was reset.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186`

`read == 0 && room > 0 && ...` survives with `room >= 0`. A read into an empty buffer always returns 0 and does not mean the stream ended; the `room > 0` guard is what tells the two apart. With the mutant such a read throws ConnectionReset, before any data still waiting is read. No test makes a zero-length read in that state.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs:186:> -Member ThrowWhenTheEndIsAResetAHeldUpWriteWasToldOf -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
