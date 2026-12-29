---
id: BL-7563
title: Assert the exit codes that command-line tests only log
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitTests, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7563 — Assert the exit codes that command-line tests only log

## Goal

Every test named below fails when the behaviour it names is broken.

## Context

From the quality and security auditors of audit 20261228-151006 at cebcce45db, checked against the planted faults by the coordinating session: none of these is planted. The audit files its own findings when it ends; the keys link them to this task.

- **Parse_UrlQueryAtMissingFile_IsRefusedWithReadError only logs the exit code, which is really 25** (Medium, `CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs:87`)
  - Key: `quality:CommandLine/Cli/Curl.Cli.UnitTests/QueryUrlTests.cs:Parse_UrlQueryAtMissingFile_IsRefusedWithReadError:name-lies`
  - ReadError appears only in Diagnostics.AssertRefusal(result, CurlExitCode.ReadError, ...), which writes a log line and never fails a test. The real assertions are IsFalse(result.IsAccepted) and the stderr lines. The product returns UploadFailed (25) through CommandLineRefusal.DataFileUnreadable, so a real check would fail today; curl 8.23.0 exits 26 for --url-query n@no-such-file-xyz.
- **About 30 CurlCommandRunner tests log the exit code through Diagnostics.Assert and never assert it** (Low, `Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs:255`)
  - Key: `quality:Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs:RunAsync_CookieJarFile_WritesTheReceivedCookieInThePlatformsLineEndings:weak-assertion`
  - Diagnostics.Assert("exit code", 0, exitCode); only writes a log line, and no Assert.* checks exitCode. The test asserts the cookie jar's text alone, so a run that wrote the jar and then exited non-zero passes. The same pattern is in CurlCommandRunnerCookieTests lines 255 to 398, AltSvcTests 260, 325 and 340 (which log exit 7), and in ProgressMeterTests, DumpHeaderTests, ConfigFileTests 112 and 123, and ExtendedAttributesTests 70 and 89.

## Acceptance criteria

- [x] Each point of the Context is fixed: the test fails when the fault it describes is put in, shown once per point, and passes on the real code. A product fault found on the way is fixed too, measured against curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Added the missing exit code assertions to the Cli and Console tests (and to three log-only helpers); test code only. Each was shown failing and the product code restored: `--url-query` missing file refused with 25; every refusal's exit code off by one; `CurlCommandRunner.RunAsync` exiting one too high. `Parse_OnLinuxOrMacOS_MoreThanMaximumWholeSeconds_IsRefused` got the same assertion but is skipped on Windows, so it was not shown failing. No product fault found.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 9b6b3b0c c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52425678662 passed
