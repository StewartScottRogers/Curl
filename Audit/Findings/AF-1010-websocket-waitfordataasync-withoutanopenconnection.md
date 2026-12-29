---
id: AF-1010
title: WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce:no-assertion
reproduction: none
task: BL-6360
tasks: BL-6360
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1010 - WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing

## Summary

Low finding from the quality auditor at `Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:154`: WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing.

## Evidence

Location: `Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:154`

The body creates the easy handle and runs 'await easy.WebSocket.WaitForDataAsync(CancellationToken.None);' with no assertion that the task completed synchronously or returned without touching a connection.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 154 -and $_.LineNumber -le 160 }
```

- Expected: at least one assertion
- Actual: no output

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the reproduction on the nested path Transfer/Engine/Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs: lines 161-162 assert Assert.IsTrue(wait.IsCompletedSuccessfully); Assert.AreEqual(0, peer.Written.Length);.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction at the file's present path: the test now asserts Assert.IsTrue(...IsCompletedSuccessfully).

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
