---
id: BL-6965
title: Fix AF-1061: Surviving mutant in FieldOf (HarTransferHook.cs:110): colon < 0 ? string.Empty -> colon <= 0 ? string.Empty
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6965 — Fix AF-1061: Surviving mutant in FieldOf (HarTransferHook.cs:110): colon < 0 ? string.Empty -> colon <= 0 ? string.Empty

## Goal

The defect the audit office reported as AF-1061 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1061 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110`

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110`

Mutant colon < 0 ? string.Empty -> colon <= 0 ? string.Empty survived every test in the twin .UnitTests project (seed 875604 sample). A header line that starts with a colon (":value") has its value dropped from the HAR file. No test gives FieldOf a line with the colon first.

Reproduction: the audit office's mutation test changed `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs line 110` as the evidence above describes (the mutant operator is `<`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs line 110`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `HarTransferHookTests.ExecuteAsync_AHeaderLineStartingWithAColon_KeepsItsValueUnderAnEmptyName` (new; header `:value` must list as `: value`). Checked by hand: with `colon <= 0` at line 110 that test fails (header dropped, "Different number of elements"); reverted, the Har fast tests pass 47, skipped 1. Test only, no production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: ec31507a 9742157d.
- 2026-12-19: Doing -> Done. Test added that kills the colon <= 0 mutant; verified by hand
