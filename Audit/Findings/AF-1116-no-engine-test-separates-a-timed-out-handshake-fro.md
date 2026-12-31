---
id: AF-1116
title: No engine test separates a timed-out handshake from other failures after the TCP connect
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:IsTimedOutAfterConnecting-and:surviving-mutant
reproduction: mutation Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41:&&
task: BL-7658
tasks: BL-7658
found: 2026-12-30
found-at: 5fd42a007a198f5149f144b147922c76a2b0bf26
scorecard: 2026-12-30_1323.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1116 - No engine test separates a timed-out handshake from other failures after the TCP connect

## Summary

Medium finding from the quality auditor at `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41`: No engine test separates a timed-out handshake from other failures after the TCP connect.

## Evidence

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41`

`connect.ExitCode == CurlExitCode.OperationTimedOut && connect.IsTcpConnectedBeforeFailure` survives with `||`. Any failure marked as having had its TCP connection open, such as a refused proxy CONNECT, would then be recorded as a failed TLS handshake when it carries connect timings. Those timings feed %{time_namelookup} and %{time_connect}. The engine's tests use only an exit 28 failure with the mark set, where both forms agree.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.FailedHandshake.cs:41:&& -Member IsTimedOutAfterConnecting -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-30: filed proposed.
- 2026-12-30: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
