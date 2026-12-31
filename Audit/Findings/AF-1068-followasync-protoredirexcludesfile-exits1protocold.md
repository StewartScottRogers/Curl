---
id: AF-1068
title: FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect never checks the exit code
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs:FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect:name-lies
reproduction: none
task: BL-7564
tasks: BL-7564
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1068 - FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect never checks the exit code

## Summary

High finding from the quality auditor at `Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs:1388`: FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect never checks the exit code.

## Evidence

Location: `Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs:1388`

The only assertion compares result.ErrorMessage with the 'is disabled (in redirect)' text. The promised exit 1 (CurlExitCode.UnsupportedProtocol) is never asserted, so another exit code would pass. The test just above it does assert result.ExitCode.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Core/Curl.Core.UnitTests/RedirectFollowerTests.cs -Pattern 'FollowAsync_ProtoRedirExcludesFile_Exits1' -SimpleMatch -Context 0,12
```

- Expected: The body asserts CurlExitCode.UnsupportedProtocol.
- Actual: The body asserts only result.ErrorMessage.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Line 1398 of the test file asserts `Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode)`.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
