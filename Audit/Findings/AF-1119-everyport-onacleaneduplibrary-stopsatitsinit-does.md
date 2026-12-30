---
id: AF-1119
title: EveryPort_OnACleanedUpLibrary_StopsAtItsInit does not check every port
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs:EveryPort_OnACleanedUpLibrary_StopsAtItsInit:name-lies
reproduction: none
task: BL-7661
tasks: BL-7661
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1119 - EveryPort_OnACleanedUpLibrary_StopsAtItsInit does not check every port

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs:31`: EveryPort_OnACleanedUpLibrary_StopsAtItsInit does not check every port.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs:31`

Lib1940, Lib1945, Lib1947 and Lib1948 run one after another on the same run.Steps, with a single `Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);` after the fourth. The result set by Lib1940 stays, so the other three could do nothing and still pass. Lib1956 to Lib1959, which the file covers, are never run in this test.

## Reproduction

Run from the repository root:

```powershell
@(Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs -Pattern 'Lib195[6-9]\.TestAsync').Count
```

- Expected: 4, with the result reset and asserted after each port.
- Actual: 0, and Lib1940, 1945, 1947 and 1948 share one assertion.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
