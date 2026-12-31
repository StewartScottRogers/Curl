---
id: AF-1122
title: The exit code of a QUIC write after a connection failure is logged but never asserted
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs:ReadAsync_ServerBreaksFlowControl_FailsTheConnectionWithRecvError:weak-assertion
reproduction: none
task: BL-7664
tasks: BL-7664
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1122 - The exit code of a QUIC write after a connection failure is logged but never asserted

## Summary

Low finding from the quality auditor at `Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs:266`: The exit code of a QUIC write after a connection failure is logged but never asserted.

## Evidence

Location: `Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs:266`

`Diagnostics.Assert("write after failure exit code", CurlExitCode.RecvError, writeError.ExitCode);` only writes to the test log. The other two values logged this way are each followed by a real Assert.AreEqual; this one is not, so a write that failed with another exit code would pass.

## Reproduction

Run from the repository root:

```powershell
@(Select-String -Path Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs -Pattern '(?<!Diagnostics\.)Assert\.AreEqual\([^;]*writeError\.ExitCode').Count
```

- Expected: 1
- Actual: 0

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
