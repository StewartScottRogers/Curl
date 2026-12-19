---
id: BL-6962
title: Fix AF-1058: Surviving mutant in WaitTurnAsync (Lib2032.cs:223): return false; -> return true;
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6962 — Fix AF-1058: Surviving mutant in WaitTurnAsync (Lib2032.cs:223): return false; -> return true;

## Goal

The defect the audit office reported as AF-1058 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1058 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223`

Location: `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs:223`

Mutant return false; -> return true; survived every test in the twin .UnitTests project (seed 875604 sample). When MultiTimeout fails, WaitTurnAsync should stop lib2032 so it ends with the failure code. Returning true carries on as though the wait succeeded, and no test makes MultiTimeout fail.

Reproduction: the audit office's mutation test changed `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs line 223` as the evidence above describes (the mutant operator is `false`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib2032.cs line 223`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killing test: `Lib1978To2306Tests.Lib2032_WhenMultiTimeoutFails_StopsBeforeWritingTheTimeoutLineOrWaiting`. The existing fault-loop test only checked a non-zero exit code, which the mutant also gave, because the failure code was already set. The mutant returns true from WaitTurnAsync, so the loop goes round again; the new test sees that as a second `lib2032.c:156` line. By hand: with line 223 changed to `return true;` the test failed (1 failed, 9 passed of the Lib2032 tests); reverted, the whole project passed (1564 passed). No production code changed, so no Measure-CodeQuality run.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 1e5b659f 9742157d.
- 2026-12-19: Doing -> Done. Mutant killed by new Lib2032 MultiTimeout-failure test
