---
id: BL-6352
title: Fix AF-1002: Lib540 going on to its second request after a test timeout in the loop is not caught
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.LibTest.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6352 — Fix AF-1002: Lib540 going on to its second request after a test timeout in the loop is not caught

## Goal

The defect the audit office reported as AF-1002 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1002 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105`

Location: `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs:105`

In LoopAsync, 'if (!steps.AbortOnTestTimeout(clock)) { return false; }' mutated to 'return true;' survived. The caller then writes 'lib540: now we do the request again' and runs LoopAsync(1). RunAsync_HangsPastTheTimeout_Aborts trips the timeout inside PerformAndCheckTimeoutAsync and asserts only 'Assert.AreEqual((int)LibTestErrorCodes.RunsForever, result.ExitCode)', so no test reaches the check at line 105.

Reproduction: the audit office's mutation test changed `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs line 105` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Conformance.LibTest.UnitLibrary/Lib540.cs line 105`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by Lib540Tests.RunAsync_TimeoutAfterTheWait_DoesNotGoOnToTheSecondRequest.

## Log

- 2026-12-04: Created.
- 2026-12-04: Added the test; mutant at Lib540.cs:105 (return true) fails it, reverted.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: 2fec6e1d 9742157d.
- 2026-12-04: Doing -> Done. test added, mutant killed
