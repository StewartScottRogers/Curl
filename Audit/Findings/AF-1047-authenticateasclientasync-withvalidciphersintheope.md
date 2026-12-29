---
id: AF-1047
title: AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs:AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing:ignored-test
reproduction: none
task: BL-6951
tasks: BL-6951
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1047 - AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs:74`: AuthenticateAsClientAsync_WithValidCiphersInTheOpenSslBuildOnWindows_FailsWithSslCipherInsteadOfThrowing ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs:74`

Line 84: Assert.Inconclusive("Only Windows lacks CipherSuitesPolicy; elsewhere the OpenSSL build applies the list.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.Ciphers.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 84.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | The file still holds Assert.Inconclusive at line 181, in the helper AssertCipherSuitesPolicyIsSupported, but only the tests at lines 148 and 165 call it. The named test (Ciphers.cs:75) does not, and asserts CurlExitCode.SslCipher and the message.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
