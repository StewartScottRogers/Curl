---
id: AF-1067
title: Parse_DataAtMissingFile_IsRefusedWithReadError... asserts UploadFailed (25), hiding that Curl exits 25 where curl exits 26
auditor: quality
severity: Critical
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:CommandLine/Cli/Curl.Cli.UnitTests/CommandLineDataFileTests.cs:Parse_DataAtMissingFile_IsRefusedWithReadErrorInCurlsThreeLines:name-lies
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
# AF-1067 - Parse_DataAtMissingFile_IsRefusedWithReadError... asserts UploadFailed (25), hiding that Curl exits 25 where curl exits 26

## Summary

Critical finding from the quality auditor at `CommandLine/Cli/Curl.Cli.UnitTests/CommandLineDataFileTests.cs:100`: Parse_DataAtMissingFile_IsRefusedWithReadError... asserts UploadFailed (25), hiding that Curl exits 25 where curl exits 26.

## Evidence

Location: `CommandLine/Cli/Curl.Cli.UnitTests/CommandLineDataFileTests.cs:100`

The name and the log line above the assertion say ReadError (26), but line 100 is Assert.AreEqual(CurlExitCode.UploadFailed, result.Refusal!.ExitCode); (25). The product is wrong today: CommandLineRefusal.DataFileUnreadable (CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineRefusal.cs:445) returns CurlExitCode.UploadFailed, while its doc comment and its sibling refusals say ReadError. Measured with curl 8.23.0: curl -sS -d @no-such-file-xyz http://127.0.0.1:9/ exits 26, and so does --url-query n@no-such-file-xyz. The same wrong 25 is pinned in CommandLineConfigFileTests, CommandLineHttpRequestOptionTests, CommandLinePostDataOptionTests, CommandLineRefusalTests, CommandLineWriteOutOptionTests, Cgr069DataFileTests, Std493DirectoryArgumentTests and CurlCommandRunnerStandardErrorFileTests (lines 187 and 207, whose log says 26).

## Reproduction

Run from the repository root:

```powershell
Select-String -Path CommandLine/Cli/Curl.Cli.UnitTests/CommandLineDataFileTests.cs -Pattern 'CurlExitCode.UploadFailed, result.Refusal' -SimpleMatch
```

- Expected: No match: the tests assert CurlExitCode.ReadError (26), as curl exits.
- Actual: Matches at lines 100, 124 and 136: Assert.AreEqual(CurlExitCode.UploadFailed, result.Refusal!.ExitCode);

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | CommandLineDataFileTests.cs:92 asserts CurlExitCode.ReadError against result.Refusal!.ExitCode and curl's three lines; UploadFailed no longer appears.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
