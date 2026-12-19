---
id: BL-6933
title: Fix AF-1029: ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt only logs the exit 85 it names
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs]
requirement: none
created: 2026-12-19
completed:
---
# BL-6933 — Fix AF-1029: ExecuteAsync_ReplyCSeqAtLongMaxValue_FailsWith85NamingIt only logs the exit 85 it names

## Goal

The defect the audit office reported as AF-1029 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1029 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs:68`

Location: `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs:68`

The exit code is checked only through Diagnostics.AssertExitCode(CurlExitCode.RtspCseqError, result). RtspDiagnostics.AssertExitCode (RtspDiagnostics.cs:118) writes an ASSERT log line and never fails. The test's one MSTest assertion is on the error message, so a CSeq failure with any exit code but the same text passes.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests/RtspProtocolHandlerAdversarialTests.cs -Pattern 'Diagnostics.AssertExitCode(CurlExitCode.RtspCseqError, result)' -SimpleMatch
```

- Expected: The test asserts Assert.AreEqual(CurlExitCode.RtspCseqError, result.ExitCode).
- Actual: Only the logging call Diagnostics.AssertExitCode checks 85. It cannot fail.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
