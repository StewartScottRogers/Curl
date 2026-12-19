---
id: BL-6936
title: Fix AF-1032: WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce never checks the "at once" it names
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6936 — Fix AF-1032: WaitAsync_AfterDecideWithNobodyWaiting_ReturnsAtOnce never checks the "at once" it names

## Goal

The defect the audit office reported as AF-1032 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1032 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs:46`

Location: `Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs:46`

The test has no assertion. It only awaits the wait with .WaitAsync(TimeSpan.FromSeconds(30)), so a WaitAsync that blocks for up to 30 seconds after Decide still passes. The name promises an immediate return, which an Assert.IsTrue(task.IsCompletedSuccessfully) before awaiting would check.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/MultiplexingNegotiationTests.cs -Pattern 'TimeSpan.FromSeconds(30)' -SimpleMatch
```

- Expected: The test asserts that the task returned by WaitAsync has already completed.
- Actual: Only a 30-second bound; no assertion.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

The test now keeps the task from WaitAsync and asserts IsCompletedSuccessfully before awaiting it, with no 30-second bound. Proved by hand: with the already-decided shortcut in MultiplexingNegotiation.WaitAsync disabled the test failed (it only timed out after 30 s before); reverted. Curl.Networking.UnitTests fast: 5924 passed, 0 failed. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Test asserts the wait is already complete; proven by disabling the shortcut
