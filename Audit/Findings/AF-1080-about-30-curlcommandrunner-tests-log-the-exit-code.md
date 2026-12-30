---
id: AF-1080
title: About 30 CurlCommandRunner tests log the exit code through Diagnostics.Assert and never assert it
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs:RunAsync_CookieJarFile_WritesTheReceivedCookieInThePlatformsLineEndings:weak-assertion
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
# AF-1080 - About 30 CurlCommandRunner tests log the exit code through Diagnostics.Assert and never assert it

## Summary

Low finding from the quality auditor at `Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs:255`: About 30 CurlCommandRunner tests log the exit code through Diagnostics.Assert and never assert it.

## Evidence

Location: `Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs:255`

Diagnostics.Assert("exit code", 0, exitCode); only writes a log line, and no Assert.* checks exitCode. The test asserts the cookie jar's text alone, so a run that wrote the jar and then exited non-zero passes. The same pattern is in CurlCommandRunnerCookieTests lines 255 to 398, AltSvcTests 260, 325 and 340 (which log exit 7), and in ProgressMeterTests, DumpHeaderTests, ConfigFileTests 112 and 123, and ExtendedAttributesTests 70 and 89.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerCookieTests.cs -Pattern 'RunAsync_CookieJarFile_WritesTheReceivedCookieInThePlatformsLineEndings' -SimpleMatch -Context 0,8
```

- Expected: Assert.AreEqual(0, exitCode); beside the log line.
- Actual: Only Diagnostics.Assert("exit code", 0, exitCode);, which cannot fail.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The cookie test now asserts `Assert.AreEqual(0, exitCode)`. A scan found no CurlCommandRunner test that logs an exit code without asserting it.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
