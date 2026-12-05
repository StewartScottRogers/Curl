---
id: BL-6361
title: Fix AF-1011: TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce asserts nothing
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-04
completed:
---
# BL-6361 — Fix AF-1011: TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce asserts nothing

## Goal

The defect the audit office reported as AF-1011 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1011 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs:7`

Location: `Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs:7`

The body is only 'IProtocolHandler handler = new PlainHandler(); await handler.TransferChainFinishedAsync(new TransferContext { ... }, TransferResult.Success(0));'. 'At once' (an already-completed ValueTask) is never checked.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 7 -and $_.LineNumber -le 12 }
```

- Expected: at least one assertion
- Actual: no output

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-04: Created.
