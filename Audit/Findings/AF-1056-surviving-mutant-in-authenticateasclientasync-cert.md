---
id: AF-1056
title: Surviving mutant in AuthenticateAsClientAsync (CertificateCheckingTlsProvider.cs:18): handshook: true -> handshook: false
auditor: quality
severity: Medium
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:AuthenticateAsClientAsync-true:surviving-mutant
reproduction: mutation Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18:true
task: BL-6960
tasks: BL-6960
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: mechanical
closed-by: 2026-12-28_1510.md
---
# AF-1056 - Surviving mutant in AuthenticateAsClientAsync (CertificateCheckingTlsProvider.cs:18): handshook: true -> handshook: false

## Summary

Medium finding from the quality auditor at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18`: Surviving mutant in AuthenticateAsClientAsync (CertificateCheckingTlsProvider.cs:18): handshook: true -> handshook: false. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18`

Mutant handshook: true -> handshook: false survived every test in the twin .UnitTests project (seed 875604 sample). The events overload of AuthenticateAsClientAsync tells the certificate check hooks whether a handshake happened. The test of that overload (TlsProviderOver_WithEvents_ChecksTheUpgradeAndKeepsAnAcceptedOne) only checks the result and that events were passed, so the hooks' handshake decision is unchecked on this path.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18:true -Member AuthenticateAsClientAsync -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the -Site command: the mutant, now at line 17, was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
