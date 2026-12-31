---
id: BL-7655
title: Fix AF-1113: No test checks that Lib2453 stops after a wrong unread-completion count
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7655 — Fix AF-1113: No test checks that Lib2453 stops after a wrong unread-completion count

## Goal

The defect the audit office reported as AF-1113 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1113 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs:142`

The `return false;` after `Expected {expected} unread completion messages` survives as `return true;`. The port then carries on with the add, the transfer and the removal instead of stopping. Run_WhenACountIsWrong_SaysSoAndEndsFailure checks the exit code and the message, which stay the same, and never checks which later calls were made.

Reproduction: the audit office's mutation test changed `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs line 142` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2453.cs line 142`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `Run_WhenACountIsWrong_SaysSoAndStopsAsAFailure` (row 5,1,0: no handle is added), mutant applied by hand. Tests only. LibTest.UnitTests: 1567 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 235ba9c4 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
