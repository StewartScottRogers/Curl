---
id: BL-7660
title: Fix AF-1118: The Lib3595 test promises the nested MIME parts are freed but never checks it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7660 — Fix AF-1118: The Lib3595 test promises the nested MIME parts are freed but never checks it

## Goal

The defect the audit office reported as AF-1118 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1118 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs:9`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs:9`

The assertions check the exit code, the empty error text, the program name, 51 builders and one part in each of the first 50. None checks disposal, and FakeMimeBuilder does not record it. Removing `root.Dispose();` at Lib3595.cs:45 would leave the test green.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib3595Tests.cs -Pattern 'AreBuiltAndFreed' -Context 0,14
```

- Expected: An assertion that the builders were disposed.
- Actual: No assertion mentions disposal.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 4ae1d7ea91. Lib3595.TestAsync now tells an optional callback each handle it creates; the test asserts all 51 are freed. With root.Dispose() removed by hand it fails. LibTest unit tests 1565 passed; Measure-CodeQuality -Library Curl.Conformance.LibTest.UnitLibrary: 0 failing members.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
