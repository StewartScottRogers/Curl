---
id: AF-1011
title: TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce asserts nothing
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs:TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce:no-assertion
reproduction: none
task: BL-6361
tasks: BL-6361
found: 2026-12-04
found-at: f039550068ef06ade31c27347dd15b363f7bbddd
scorecard: 2026-12-04_1412.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1011 - TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce asserts nothing

## Summary

Low finding from the quality auditor at `Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs:7`: TransferChainFinishedAsync_HandlerWithoutTheMember_CompletesAtOnce asserts nothing.

## Evidence

Location: `Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs:7`

The body is only 'IProtocolHandler handler = new PlainHandler(); await handler.TransferChainFinishedAsync(new TransferContext { ... }, TransferResult.Success(0));'. 'At once' (an already-completed ValueTask) is never checked.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs -Pattern 'Assert' | Where-Object { $_.LineNumber -ge 7 -and $_.LineNumber -le 12 }
```

- Expected: at least one assertion
- Actual: no output

## Re-audits

- 2026-12-19 | 2026-12-19_0307.md | reproduces: no | Ran the reproduction on the nested path Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ProtocolHandlerChainFinishedTests.cs: line 13 asserts Assert.IsTrue(finished.IsCompletedSuccessfully);.
- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction at the file's present path: the test now asserts Assert.IsTrue(...IsCompletedSuccessfully).

## Log

- 2026-12-04: filed proposed.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
