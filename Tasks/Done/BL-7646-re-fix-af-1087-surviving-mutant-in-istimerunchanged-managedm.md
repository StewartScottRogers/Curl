---
id: BL-7646
title: Re-fix AF-1087: Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7646 — Re-fix AF-1087: Surviving mutant in IsTimerUnchanged (ManagedMultiTransfer.Timer.cs:53): reportedTimerMilliseconds > 0 -> >= 0

## Goal

The defect the audit office reported as AF-1087 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1087 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Re-fix: the earlier task(s) BL-7564 reached Done, and a later re-audit by the quality auditor found the reproduction still reproduces:

- 2026-12-30 | 2026-12-30_1323.md | reproduces: yes (runner rerun on clean commit) | Ran the -Site command: survived (ManagedMultiTransfer.Timer.cs:53 `>`, IsTimerUnchanged; `timer > 0` changed to `timer >= 0`). Runner's targeted mutation rerun on the clean audited commit: survived.

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53`

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs:53`

The method decides whether the application's timer callback is told again. With the mutant, a new positive timer due within 1 ms of an already told timer of 0 counts as unchanged, so the callback is not told of it. An application driven by that callback whose 0 timer has already fired could then have no timer set. No test covers a move from 0 to a timer due at almost the same time.

Reproduction: the audit office's mutation test changed `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs line 53` as the evidence above describes (the mutant operator is `>`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Timer.cs line 53`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `SocketActionAsync_DeadlineNowOneMillisecondBeforeAToldOne_IsToldZero` (`timer > 0` to `>= 0`, the survivor the evidence names). The other operand on line 53 (`reportedTimerMilliseconds > 0` to `>= 0`, the title's mutant) was already killed by BL-7564's `SocketActionAsync_DeadlineOneMillisecondAfterAToldZero_IsTold`; both mutants applied by hand, each failed. Tests only. Engine.UnitTests: 3927 passed, 7 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: aed5252d 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
