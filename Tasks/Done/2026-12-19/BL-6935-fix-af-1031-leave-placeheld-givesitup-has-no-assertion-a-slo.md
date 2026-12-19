---
id: BL-6935
title: Fix AF-1031: Leave_PlaceHeld_GivesItUp has no assertion: a slot that keeps its place hangs the test instead of failing it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6935 — Fix AF-1031: Leave_PlaceHeld_GivesItUp has no assertion: a slot that keeps its place hangs the test instead of failing it

## Goal

The defect the audit office reported as AF-1031 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1031 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs:59`

Location: `Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs:59`

The body awaits a waiter and asserts nothing. That the place was given up shows only by the await completing, so a regression hangs the run until the test-host timeout rather than failing with a message.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Hosts/Curl/Curl.Console.UnitTests/ParallelHostSlotTests.cs -Pattern 'Assert' -SimpleMatch
```

- Expected: A match within Leave_PlaceHeld_GivesItUp: an assertion that the waiter got the place.
- Actual: No assertion in the test's body (lines 59 onward).

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Added two assertions to Leave_PlaceHeld_GivesItUp: the waiter is not completed before the slot leaves, and IsCompletedSuccessfully after Leave plus StartReleased, before the await. Proved by hand: with the hosts.Leave call in ParallelHostSlot.Leave disabled the test failed with a message (previously it hung); reverted. Curl.Console.UnitTests fast: 3824 passed, 0 failed. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Added assertions that the waiter queues, then gets the place; proven by breaking Leave
