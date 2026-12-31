---
id: BL-7661
title: Fix AF-1119: EveryPort_OnACleanedUpLibrary_StopsAtItsInit does not check every port
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7661 — Fix AF-1119: EveryPort_OnACleanedUpLibrary_StopsAtItsInit does not check every port

## Goal

The defect the audit office reported as AF-1119 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1119 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs:31`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs:31`

Lib1940, Lib1945, Lib1947 and Lib1948 run one after another on the same run.Steps, with a single `Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);` after the fourth. The result set by Lib1940 stays, so the other three could do nothing and still pass. Lib1956 to Lib1959, which the file covers, are never run in this test.

Reproduction, from the finding:

Run from the repository root:

```powershell
@(Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1940To1960Tests.cs -Pattern 'Lib195[6-9]\.TestAsync').Count
```

- Expected: 4, with the result reset and asserted after each port.
- Actual: 0, and Lib1940, 1945, 1947 and 1948 share one assertion.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 1d30665594. Each of Lib1940, 1945, 1947, 1948 and 1955 to 1959 now starts from CURLE_OK and is asserted alone; the reproduction counts 4. LibTest unit tests 1565 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
