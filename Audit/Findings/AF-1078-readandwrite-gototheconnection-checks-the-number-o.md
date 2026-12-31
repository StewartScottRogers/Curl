---
id: AF-1078
title: ReadAndWrite_GoToTheConnection checks the number of bytes read, never the bytes
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs:ReadAndWrite_GoToTheConnection:weak-assertion
reproduction: none
task: BL-7566
tasks: BL-7566
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1078 - ReadAndWrite_GoToTheConnection checks the number of bytes read, never the bytes

## Summary

Low finding from the quality auditor at `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs:8`: ReadAndWrite_GoToTheConnection checks the number of bytes read, never the bytes.

## Evidence

Location: `Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs:8`

The connection is scripted with bytes 1 and 2, and the test asserts read is 2 but never looks at buffer. A read that returned the count without filling the caller's buffer would pass.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests/Client/ConnectionStreamTests.cs -Pattern 'buffer' -SimpleMatch
```

- Expected: An assertion on the buffer's first two bytes.
- Actual: Two matches, lines 12 and 14: the declaration and the read. No assertion uses it.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 19 of the test file asserts the buffer is exactly 1, 2, 0, 0.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
