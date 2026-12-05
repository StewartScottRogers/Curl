---
id: BL-6353
title: Fix AF-1003: No test shows that a tick after Finish draws nothing
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6353 — Fix AF-1003: No test shows that a tick after Finish draws nothing

## Goal

The defect the audit office reported as AF-1003 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1003 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379`

Location: `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs:379`

Finish sets 'finished = true;' under the gate, and the ticker path checks 'if (finished || !IsDrawingLive)' (line 281). Mutating it to 'finished = false;' survived, so a tick that was already waiting on the gate when Finish ran can draw another meter frame after the done draws, and no test notices.

Reproduction: the audit office's mutation test changed `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs line 379` as the evidence above describes (the mutant operator is `true`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Engine.UnitLibrary/TransferProgressRecorder.cs line 379`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `TransferProgressRecorderTests.ReportTimePassed_AfterFinish_DrawsNothingMore`.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: 70ba45fb 9742157d.
- 2026-12-04: Added the test; mutant finished = false fails it, reverted.
- 2026-12-04: Doing -> Done. test added
