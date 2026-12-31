---
id: AF-1072
title: Parse_UrlQueryAtMissingFile_IsRefusedWithReadError only logs the exit code, which is really 25
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs:Parse_UrlQueryAtMissingFile_IsRefusedWithReadError:name-lies
reproduction: none
task: BL-7563
tasks: BL-7563
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1072 - Parse_UrlQueryAtMissingFile_IsRefusedWithReadError only logs the exit code, which is really 25

## Summary

Medium finding from the quality auditor at `CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs:87`: Parse_UrlQueryAtMissingFile_IsRefusedWithReadError only logs the exit code, which is really 25.

## Evidence

Location: `CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs:87`

ReadError appears only in Diagnostics.AssertRefusal(result, CurlExitCode.ReadError, ...), which writes a log line and never fails a test. The real assertions are IsFalse(result.IsAccepted) and the stderr lines. The product returns UploadFailed (25) through CommandLineRefusal.DataFileUnreadable, so a real check would fail today; curl 8.23.0 exits 26 for --url-query n@no-such-file-xyz.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs -Pattern 'Parse_UrlQueryAtMissingFile_IsRefusedWithReadError' -SimpleMatch -Context 0,22
```

- Expected: An Assert.AreEqual(CurlExitCode.ReadError, ...) on the refusal's exit code.
- Actual: Only a Diagnostics log call names ReadError; no assertion checks the exit code.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 98 of the test file asserts CurlExitCode.ReadError against result.Refusal!.ExitCode.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
