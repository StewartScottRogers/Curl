---
id: AF-1070
title: ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18 never checks the exit code
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18:name-lies
reproduction: none
task: BL-7568
tasks: BL-7568
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1070 - ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18 never checks the exit code

## Summary

High finding from the quality auditor at `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:38`: ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18 never checks the exit code.

## Evidence

Location: `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs:38`

The body asserts run.Result.ErrorMessage and run.OutputText only. The promised 18 (CurlExitCode.PartialFile) is not asserted, though the sibling test above compares the whole TransferResult.Failure(CurlExitCode.PartialFile, ...).

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd543Tests.cs -Pattern 'ExecuteAsync_SizeFromTheOpeningReply' -SimpleMatch -Context 0,7
```

- Expected: The body asserts CurlExitCode.PartialFile.
- Actual: The body asserts the message and the output only.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 42 of the test file asserts a TransferResult.Failure(CurlExitCode.PartialFile, ...).

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
