---
id: BL-6953
title: Fix AF-1049: AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6953 — Fix AF-1049: AuthenticateAsClientAsync_WithTls12CeilingAgainstATls13OnlyServerInTheSchannelBuildOnWindows_ReportsTheMeasuredUnsupportedFunction ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1049 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1049 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:378`

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs:378`

Line 386: Assert.Inconclusive("Only Windows' Schannel returns a security status; other platforms have no Win32Exception to name.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 386.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Removed the Diagnostics lines and Assert.Inconclusive; the test now carries [OSCondition(OperatingSystems.Windows)] and runs its check on Windows (it passes there). The other Assert.Inconclusive hits left in the file are BL-6954's Linux test and the TLS 1.3 availability probe, not this test. Proved by hand: renaming SEC_E_UNSUPPORTED_FUNCTION in TlsFailureMessages' status-name table made this test fail; reverted. Curl.Networking.UnitTests fast: 5924 passed, 0 failed. No production change.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Inconclusive replaced by an OSCondition; proven by renaming the status
