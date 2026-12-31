---
id: AF-1120
title: The test that TLS providers carry this computer's policy checks only that one is present
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs:PublicConstructors_OnWindows_CarryThisComputersPolicy:weak-assertion
reproduction: none
task: BL-7662
tasks: BL-7662
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1120 - The test that TLS providers carry this computer's policy checks only that one is present

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs:181`: The test that TLS providers carry this computer's policy checks only that one is present.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs:181`

Both assertions are `Assert.IsNotNull(... .WindowsPolicy!.CipherSuites)`. A provider holding an empty or default policy instead of the one read from this computer would pass, although the name says whose policy it is.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/WindowsTlsPolicyTests.cs -Pattern 'PublicConstructors_OnWindows_CarryThisComputersPolicy' -Context 0,5
```

- Expected: The policy is compared with the one read from this computer.
- Actual: Two IsNotNull checks.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
