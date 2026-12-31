---
id: BL-7666
title: Fix AF-1124: A --connect-to test never checks the destination its name promises
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7666 — Fix AF-1124: A --connect-to test never checks the destination its name promises

## Goal

The defect the audit office reported as AF-1124 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1124 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs:43`

Location: `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs:43`

The entry maps to 127.0.0.1:9, but the only assertion is `Assert.IsTrue(destination.IsMapped);`. A mapping to a wrong host or port would pass. The sibling test in the same file does check 127.0.0.1.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/FitnessStd390Tests.cs -Pattern 'Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination' -Context 0,8
```

- Expected: The mapped host and port are asserted.
- Actual: Only IsMapped is asserted.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit b2e65f97c8. Added the host and port assertions. Networking unit tests 8569 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
