---
id: AF-1071
title: AKeyBelowTheSecurityLevel_IsExit58 never checks the exit code
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
key: quality:Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:AKeyBelowTheSecurityLevel_IsExit58:name-lies
reproduction: none
task: BL-7565
tasks: BL-7565
found: 2026-12-28
found-at: cebcce45dba0a59ce9b1352300ba3ca5cf758279
scorecard: 2026-12-28_1510.md
duplicate-of:
closed: 2026-12-30
closed-how: reliable-reaudit
closed-by: 2026-12-30_1323.md
---
# AF-1071 - AKeyBelowTheSecurityLevel_IsExit58 never checks the exit code

## Summary

High finding from the quality auditor at `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:175`: AKeyBelowTheSecurityLevel_IsExit58 never checks the exit code.

## Evidence

Location: `Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs:175`

The body asserts whether a certificate loaded and failure?.ErrorMessage. The promised 58 (CurlExitCode.SslCertProblem) is never asserted, so a refusal with the same text and another exit code passes.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Transfer/Networking/Curl.Networking.UnitTests/Pkcs12HandBuiltKeyTests.cs -Pattern 'AKeyBelowTheSecurityLevel_IsExit58' -SimpleMatch -Context 0,14
```

- Expected: The body asserts CurlExitCode.SslCertProblem for the refused row.
- Actual: The body asserts only loaded and failure?.ErrorMessage.

## Re-audits

- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | The helper AssertFailed asserts CurlExitCode.SslCertProblem at line 256.

## Log

- 2026-12-28: filed proposed.
- 2026-12-28: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces.
