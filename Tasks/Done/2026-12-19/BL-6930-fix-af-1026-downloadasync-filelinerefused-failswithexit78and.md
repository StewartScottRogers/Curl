---
id: BL-6930
title: Fix AF-1026: DownloadAsync_FileLineRefused_FailsWithExit78AndLibssh2sMessage promises exit 78 but its helper asserts only the message text
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6930 — Fix AF-1026: DownloadAsync_FileLineRefused_FailsWithExit78AndLibssh2sMessage promises exit 78 but its helper asserts only the message text

## Goal

The defect the audit office reported as AF-1026 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1026 (High, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs:116`

Location: `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs:116`

The test calls AssertFailure(outcome, ...), and AssertFailure (ScpFileDownloadTests.cs:371-375) checks only the message: Diagnostics.AssertText(...) only logs, and its one real assertion is Assert.AreEqual(new SshTransferException(CurlExitCode.RemoteFileNotFound, message).Message, outcome.Failure?.Message, "message"). That compares Message strings, so nothing checks that the failure carries exit 78. A failure built with any other exit code but the same text passes.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/Scp/ScpFileDownloadTests.cs -Pattern 'outcome.Failure?.Message, "message"' -SimpleMatch
```

- Expected: AssertFailure also asserts the exit code: an Assert.AreEqual of CurlExitCode.RemoteFileNotFound (78) against the failure's ExitCode.
- Actual: ScpFileDownloadTests.cs:374 is the helper's only real assertion, and it compares Message strings. There is no ExitCode assertion in AssertFailure.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Already fixed by BL-6929 (fef0a9f3b7): `AssertFailure` in ScpFileDownloadTests.cs now also does `Assert.AreEqual(CurlExitCode.RemoteFileNotFound, outcome.Failure.ExitCode, "exit code")`, and `DownloadAsync_FileLineRefused_FailsWithExit78AndLibssh2sMessage` calls that helper (line 120).

Proof by hand: in `Wire/Ssh/Curl.Ssh.UnitLibrary/SshTransferException.cs`, `ScpProtocolError` changed to `new(CurlExitCode.ReadError, message)` (same message, other exit code). Running the FileLineRefused and TimesLineRefused rows then failed with "Assertion failed. Expected values to be equal. expected: RemoteFileNotFound" (message assertion passed, exit-code assertion failed). Change reverted (`git checkout`); working tree clean. Fast tests of Curl.Original.Protocol.Ssh.UnitTests pass on the reverted tree; no production code changed by this task.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Already fixed by BL-6929; AssertFailure asserts exit 78, proven by mutation (see Notes)
