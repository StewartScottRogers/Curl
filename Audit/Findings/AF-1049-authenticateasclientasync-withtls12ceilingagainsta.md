---
id: AF-1049
title: AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction:ignored-test
reproduction: none
task: BL-7565
tasks: BL-6953, BL-7565
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1049 - AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:378`: AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:378`

Line 386: Assert.Inconclusive("Only Windows' Schannel returns a security status; other platforms have no Win32Exception to name.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 386.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | The reproduction still matches, in the helper AssertTls13IsAvailableAsync (SslStreamTlsProviderTests.cs:1328). The named test calls it at line 375, so it can still end as inconclusive.
- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | SslStreamTlsProviderTests.cs holds no Assert.Inconclusive; the tests are gated by OSCondition attributes.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
