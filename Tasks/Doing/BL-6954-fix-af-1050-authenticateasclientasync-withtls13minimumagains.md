---
id: BL-6954
title: Fix AF-1050: AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheOpenSslBuildOnLinux_ReportsTheOpenSslErrorString ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs]
requirement: none
created: 2026-12-19
completed:
---
# BL-6954 — Fix AF-1050: AuthenticateAsClientAsync_WithTls13MinimumAgainstATls12OnlyServerInTheOpenSslBuildOnLinux_ReportsTheOpenSslErrorString ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1050 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1050 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:406`

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:406`

Line 413: Assert.Inconclusive("Only Linux's SslStream runs on OpenSSL and carries an OpenSSL error string.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 413.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
