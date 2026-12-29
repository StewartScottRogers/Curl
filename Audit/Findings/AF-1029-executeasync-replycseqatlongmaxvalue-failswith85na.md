---
id: AF-1029
title: ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt only logs the exit 85 it names
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs:ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt:name-lies
reproduction: none
task: BL-6933
tasks: BL-6933
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1029 - ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt only logs the exit 85 it names

## Summary

High finding from the quality auditor at `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs:68`: ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt only logs the exit 85 it names. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs:68`

The exit code is checked only through Diagnostics.AssertExitCode(CurlExitCode.RtspCseqError, result). RtspDiagnostics.AssertExitCode (RtspDiagnostics.cs:118) writes an ASSERT log line and never fails. The test's one MSTest assertion is on the error message, so a CSeq failure with any exit code but the same text passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs -Pattern 'Diagnostics.AssertExitCode(CurlExitCode.RtspCseqError, result)' -SimpleMatch
```

- Expected: The test asserts Assert.AreEqual(CurlExitCode.RtspCseqError, result.ExitCode).
- Actual: Only the logging call Diagnostics.AssertExitCode checks 85. It cannot fail.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The test now has Assert.AreEqual(CurlExitCode.RtspCseqError, result.ExitCode).

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
