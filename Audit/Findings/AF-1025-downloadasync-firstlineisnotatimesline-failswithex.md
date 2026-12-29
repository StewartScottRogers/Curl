---
id: AF-1025
title: DownloadAsync_FirstLineIsNotATimesLine_FailsWithExit78AndOneAcknowledgementAsMeasured promises exit 78 but its helper asserts only the message text
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs:DownloadAsync_FirstLineIsNotATimesLine_FailsWithExit78AndOneAcknowledgementAsMeasured:name-lies
reproduction: none
task: BL-6929
tasks: BL-6929
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1025 - DownloadAsync_FirstLineIsNotATimesLine_FailsWithExit78AndOneAcknowledgementAsMeasured promises exit 78 but its helper asserts only the message text

## Summary

High finding from the quality auditor at `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs:93`: DownloadAsync_FirstLineIsNotATimesLine_FailsWithExit78AndOneAcknowledgementAsMeasured promises exit 78 but its helper asserts only the message text. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs:93`

The test calls AssertFailure(outcome, ...), and AssertFailure (ScpFileDownloadTests.cs:371-375) checks only the message: Diagnostics.AssertText(...) only logs, and its one real assertion is Assert.AreEqual(new SshTransferException(CurlExitCode.RemoteFileNotFound, message).Message, outcome.Failure?.Message, "message"). That compares Message strings, so nothing checks that the failure carries exit 78. A failure built with any other exit code but the same text passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs -Pattern 'outcome.Failure?.Message, "message"' -SimpleMatch
```

- Expected: AssertFailure also asserts the exit code: an Assert.AreEqual of CurlExitCode.RemoteFileNotFound (78) against the failure's ExitCode.
- Actual: ScpFileDownloadTests.cs:374 is the helper's only real assertion, and it compares Message strings. There is no ExitCode assertion in AssertFailure.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The pattern still matches line 374, but the helper AssertFailure now also asserts Assert.AreEqual(CurlExitCode.RemoteFileNotFound, outcome.Failure.ExitCode, "exit code") at line 376, so the exit code is checked.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
