---
id: BL-6961
title: Fix AF-1057: Surviving mutant in WaitForTheTransferAsync (Lib1925.cs:110): || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6961 — Fix AF-1057: Surviving mutant in WaitForTheTransferAsync (Lib1925.cs:110): || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock)

## Goal

The defect the audit office reported as AF-1057 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1057 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs:110`

Mutant || !steps.AbortOnTestTimeout(clock) -> && !steps.AbortOnTestTimeout(clock) survived every test in the twin .UnitTests project (seed 875604 sample). The loop's test-timeout abort decides when lib1925 gives up and what result code it ends with. With &&, the timeout check no longer ends the wait on its own, and no Lib1925 test drives the timeout path.

Reproduction: the audit office's mutation test changed `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs line 110` as the evidence above describes (the mutant operator is `||`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1925.cs line 110`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The existing slowPerform/slowPoll test passed under the mutant because, after the poll at line 110 no longer ended the loop, the next iteration's perform check at line 92 aborted with the same result code and message. The difference is one extra perform. New test `Lib1925Tests.Run_WhenThePollTakesTooLong_AbortsAtOnceWithoutPerformingAgain` counts performs (expects 1). Applied the mutant by hand: that test failed (1 of 16 failed); reverted: all 1564 fast tests in Curl.Conformance.LibTest.UnitTests pass. No production code changed.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: fc3bd95e 9742157d.
- 2026-12-19: Doing -> Done. Test added that kills the mutant
