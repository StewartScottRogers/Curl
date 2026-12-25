---
id: AF-1010
title: WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce asserts nothing
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Engine.UnitTests/ManagedEasyTransferTests.WebSocket.cs:WebSocket_WaitForDataAsync_WithoutAnOpenConnection_CompletesAtOnce:no-assertion
reproduction: none
task: BL-6360
tasks: BL-6360
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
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

## Log

- 2026-12-04: filed proposed.
