---
id: BL-6359
title: Fix AF-1009: WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce asserts nothing, so 'at once' is unchecked
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Api.UnitTests]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6359 — Fix AF-1009: WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce asserts nothing, so 'at once' is unchecked

## Goal

The defect the audit office reported as AF-1009 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1009 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs:10`

Location: `Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs:10`

The body is only 'IEasyWebSocket webSocket = new NonWaitingWebSocket(); await webSocket.WaitForDataAsync(CancellationToken.None);'. Nothing checks that the returned task was already complete, so a default that waits a long time still passes, and one that never completes hangs instead of failing.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 10 -and $_.LineNumber -le 15 }
```

- Expected: at least one assertion
- Actual: no output

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Test now asserts the returned ValueTask IsCompletedSuccessfully; proven to fail with a delaying default.
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: Doing -> Done. done
