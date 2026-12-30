---
id: AF-1118
title: The Lib3595 test promises the nested MIME parts are freed but never checks it
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs:RunAsync_FiftyNestedLevels_AreBuiltAndFreed:name-lies
reproduction: none
task: BL-7660
tasks: BL-7660
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1118 - The Lib3595 test promises the nested MIME parts are freed but never checks it

## Summary

Medium finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs:9`: The Lib3595 test promises the nested MIME parts are freed but never checks it.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs:9`

The assertions check the exit code, the empty error text, the program name, 51 builders and one part in each of the first 50. None checks disposal, and FakeMimeBuilder does not record it. Removing `root.Dispose();` at Lib3595.cs:45 would leave the test green.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs -Pattern 'AreBuiltAndFreed' -Context 0,14
```

- Expected: An assertion that the builders were disposed.
- Actual: No assertion mentions disposal.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
