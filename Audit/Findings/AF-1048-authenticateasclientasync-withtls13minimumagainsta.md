---
id: AF-1048
title: AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheSchannelBuildOnWindows_ReportsTheSecurityStatus ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: proposed
reason:
key: quality:Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheSchannelBuildOnWindows_ReportsTheSecurityStatus:ignored-test
reproduction: none
task: none
tasks:
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1048 - AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheSchannelBuildOnWindows_ReportsTheSecurityStatus ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:352`: AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheSchannelBuildOnWindows_ReportsTheSecurityStatus ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:352`

Line 359: Assert.Inconclusive("Only Windows' Schannel returns a security status; other platforms have no Win32Exception to name.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 359.

## Re-audits

## Log

- 2026-12-19: filed proposed.
