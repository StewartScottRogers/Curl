---
id: AF-1055
title: Surviving mutant in ExtensionTlsTrust (ExtensionTlsTrust.cs:23): bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true
auditor: quality
severity: Medium
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:ExtensionTlsTrust-false:surviving-mutant
reproduction: mutation Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23:false
task: BL-6959
tasks: BL-6959
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1055 - Surviving mutant in ExtensionTlsTrust (ExtensionTlsTrust.cs:23): bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true

## Summary

Medium finding from the quality auditor at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23`: Surviving mutant in ExtensionTlsTrust (ExtensionTlsTrust.cs:23): bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23`

Mutant bool SkipRevocationCheck = false -> bool SkipRevocationCheck = true survived every test in the twin .UnitTests project (seed 875604 sample). The default is what every extension gets when no trust is given (ExtensionOptionValues.cs:24: tlsTrust ?? new ExtensionTlsTrust()). Flipping it turns certificate revocation checking off by default for extension TLS connections, and no test pins the default.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/ExtensionTlsTrust.cs:23:false -Member ExtensionTlsTrust -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
