---
id: AF-1073
title: Load_UnreadableFile_FailsWithReadError asserts FailedInit
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs:Load_UnreadableFile_FailsWithReadError:name-lies
reproduction: none
task: BL-7567
tasks: BL-7567
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1073 - Load_UnreadableFile_FailsWithReadError asserts FailedInit

## Summary

Medium finding from the quality auditor at `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs:28`: Load_UnreadableFile_FailsWithReadError asserts FailedInit.

## Evidence

Location: `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs:28`

The name promises ReadError (26); the body asserts Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode); (2). The library uses FailedInit for every --http-file refusal, so the name is what misleads.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/HttpFileEnvironmentTests.cs -Pattern 'Load_UnreadableFile_FailsWithReadError' -SimpleMatch -Context 0,6
```

- Expected: The name and the asserted exit code agree.
- Actual: The name says ReadError and the body asserts CurlExitCode.FailedInit.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The test is now Load_UnreadableFile_FailsWithExit2 and asserts FailedInit, which is 2; the old name is gone.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
