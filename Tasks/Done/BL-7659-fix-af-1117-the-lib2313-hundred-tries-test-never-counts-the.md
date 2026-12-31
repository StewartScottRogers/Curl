---
id: BL-7659
title: Fix AF-1117: The Lib2313 hundred-tries test never counts the tries
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7659 — Fix AF-1117: The Lib2313 hundred-tries test never counts the tries

## Goal

The defect the audit office reported as AF-1117 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1117 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs:164`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs:164`

The name promises that the port gives up after a hundred tries. The only assertion is `Assert.AreEqual((int)CurlCode.Again, result.ExitCode);`. Changing the `round < 100` loop limit in Lib2313.cs to another number leaves that result the same.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib2313Tests.cs -Pattern 'GivesUpAfterAHundredTries' -Context 0,9
```

- Expected: An assertion that the receive was tried 100 times.
- Actual: Only the exit code is asserted.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 906b797908. PairScriptedWebSocket now counts receives and the test asserts 102 (two idle PINGs plus 100 tries); with the limit changed to 99 by hand it fails. LibTest unit tests 1565 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
