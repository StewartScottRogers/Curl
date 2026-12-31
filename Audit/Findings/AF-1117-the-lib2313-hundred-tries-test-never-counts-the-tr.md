---
id: AF-1117
title: The Lib2313 hundred-tries test never counts the tries
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs:RunAsync_WhenTheReceiveBehindThePingNeverEnds_GivesUpAfterAHundredTries:name-lies
reproduction: none
task: BL-7659
tasks: BL-7659
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1117 - The Lib2313 hundred-tries test never counts the tries

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs:164`: The Lib2313 hundred-tries test never counts the tries.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs:164`

The name promises that the port gives up after a hundred tries. The only assertion is `Assert.AreEqual((int)CurlCode.Again, result.ExitCode);`. Changing the `round < 100` loop limit in Lib2313.cs to another number leaves that result the same.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs -Pattern 'GivesUpAfterAHundredTries' -Context 0,9
```

- Expected: An assertion that the receive was tried 100 times.
- Actual: Only the exit code is asserted.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
