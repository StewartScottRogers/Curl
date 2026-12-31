---
id: BL-7665
title: Fix AF-1123: The Lib1678 import-64-times test compares with the production constant, not 64
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7665 — Fix AF-1123: The Lib1678 import-64-times test compares with the production constant, not 64

## Goal

The defect the audit office reported as AF-1123 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1123 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs:119`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs:119`

The name says 64 imports. The assertion is `Assert.HasCount(Lib1678.ImportCount, keys)`, which reads the count from the code under test, so changing that constant changes both sides and the test still passes.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1649To1906Tests.cs -Pattern 'Lib1678\.ImportCount'
```

- Expected: The count is asserted as 64.
- Actual: The count is asserted as Lib1678.ImportCount.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 1abce056f9. The test asserts 64 instead of Lib1678.ImportCount. LibTest unit tests 1565 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
