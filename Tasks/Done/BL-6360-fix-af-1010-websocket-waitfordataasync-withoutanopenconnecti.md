---
id: BL-6360
title: Fix AF-1010: WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitTests]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6360 — Fix AF-1010: WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing

## Goal

The defect the audit office reported as AF-1010 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1010 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:154`

Location: `Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:154`

The body creates the easy handle and runs 'await easy.WebSocket.WaitForDataAsync(CancellationToken.None);' with no assertion that the task completed synchronously or returned without touching a connection.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 154 -and $_.LineNumber -le 160 }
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
- 2026-12-04: Backlog -> Doing. lane work Criteria at claim: b49d23ab 9742157d.
- 2026-12-04: Test now asserts the wait completed synchronously and nothing was written to the connection.
- 2026-12-04: Doing -> Done. test strengthened
