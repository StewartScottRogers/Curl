---
id: AF-1123
title: The Lib1678 import-64-times test compares with the production constant, not 64
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs:Lib1678_LibraryWithSslsExport_ImportsThePacket64TimesOverASharedSessionCache:weak-assertion
reproduction: none
task: BL-7665
tasks: BL-7665
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1123 - The Lib1678 import-64-times test compares with the production constant, not 64

## Summary

Low finding from the quality auditor at `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs:119`: The Lib1678 import-64-times test compares with the production constant, not 64.

## Evidence

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs:119`

The name says 64 imports. The assertion is `Assert.HasCount(Lib1678.ImportCount, keys)`, which reads the count from the code under test, so changing that constant changes both sides and the test still passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs -Pattern 'Lib1678\.ImportCount'
```

- Expected: The count is asserted as 64.
- Actual: The count is asserted as Lib1678.ImportCount.

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
