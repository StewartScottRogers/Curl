---
id: AF-1069
title: ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2 never checks the exit code
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2:name-lies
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
# AF-1069 - ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2 never checks the exit code

## Summary

High finding from the quality auditor at `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:33`: ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2 never checks the exit code.

## Evidence

Location: `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs:33`

The body asserts only failure.Message. The sibling at line 25 asserts (CurlExitCode.FailedInit, message) together. Changing the exit code of this refusal (HttpFileParser.cs:173) would not fail this test.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitTests/FitnessExt257Tests.cs -Pattern 'ArgumentsFor_AnAtFileThatIsNotUtf8_FailsWithExit2' -SimpleMatch -Context 0,6
```

- Expected: The body asserts CurlExitCode.FailedInit.
- Actual: The body asserts only failure.Message.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 37 of the test file asserts (CurlExitCode.FailedInit, message) against (failure.ExitCode, failure.Message).

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
