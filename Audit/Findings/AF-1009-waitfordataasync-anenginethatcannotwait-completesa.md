---
id: AF-1009
title: WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce asserts nothing, so 'at once' is unchecked
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs:WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce:no-assertion
reproduction: none
task: BL-6359
tasks: BL-6359
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1009 - WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce asserts nothing, so 'at once' is unchecked

## Summary

Low finding from the quality auditor at `Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs:10`: WaitForDataAsync_AnEngineThatCannotWait_CompletesAtOnce asserts nothing, so 'at once' is unchecked.

## Evidence

Location: `Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs:10`

The body is only 'IEasyWebSocket webSocket = new NonWaitingWebSocket(); await webSocket.WaitForDataAsync(CancellationToken.None);'. Nothing checks that the returned task was already complete, so a default that waits a long time still passes, and one that never completes hangs instead of failing.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 10 -and $_.LineNumber -le 15 }
```

- Expected: at least one assertion
- Actual: no output

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | The flat path no longer exists (ADR-1540 layout). Ran the same Select-String on Hosts/Api/Curl.Api.UnitTests/WebSockets/IEasyWebSocketWaitForDataTests.cs: line 16 now asserts Assert.IsTrue(waiting.IsCompletedSuccessfully). The weak check is gone.

## Log

- 2026-12-04: filed proposed.
