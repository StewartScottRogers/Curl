---
id: BL-7656
title: Fix AF-1114: No test checks that Lib533 stops on a failed select or on the test timeout alone
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7656 — Fix AF-1114: No test checks that Lib533 stops on a failed select or on the test timeout alone

## Goal

The defect the audit office reported as AF-1114 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1114 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs:70`

`if (!await steps.SelectTestAsync(...) || !steps.AbortOnTestTimeout(clock))` survives with `&&`. The loop then stops only when the select failed and the timeout passed together: a failed select goes on, and a transfer that hangs with working selects never reaches its timeout guard.

Reproduction: the audit office's mutation test changed `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs line 70` as the evidence above describes (the mutant operator is `||`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib533.cs line 70`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `RunAsync_ASelectThatFails_StopsWithNoFurtherPerform` and `RunAsync_TheTestTimeoutPassingInAWorkingSelect_StopsWithNoFurtherPerform`, mutant applied by hand. Tests only. LibTest.UnitTests: 1567 passed.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 91fe8735 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
