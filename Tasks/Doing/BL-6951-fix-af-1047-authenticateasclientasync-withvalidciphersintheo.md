---
id: BL-6951
title: Fix AF-1047: AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs]
requirement: none
created: 2026-12-19
completed:
---
# BL-6951 — Fix AF-1047: AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1047 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1047 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs:74`

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs:74`

Line 84: Assert.Inconclusive("Only Windows lacks CipherSuitesPolicy; elsewhere the OpenSSL build applies the list.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 84.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
