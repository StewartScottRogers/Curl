---
id: AF-1054
title: Surviving mutant in PrefixMatches (NoProxyList.cs:98): bits <= addressBits -> bits < addressBits
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:PrefixMatches-le:surviving-mutant
reproduction: mutation Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98:<=
task: BL-6958
tasks: BL-6958
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: mechanical
closed-by: 2026-12-28_1510.md
---
# AF-1054 - Surviving mutant in PrefixMatches (NoProxyList.cs:98): bits <= addressBits -> bits < addressBits

## Summary

High finding from the quality auditor at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98`: Surviving mutant in PrefixMatches (NoProxyList.cs:98): bits <= addressBits -> bits < addressBits. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98`

Mutant bits <= addressBits -> bits < addressBits survived every test in the twin .UnitTests project (seed 875604 sample). With <, a full-length CIDR noproxy entry (/32 for IPv4, /128 for IPv6) no longer matches its own address, so a request an extension sends to that host goes through the proxy instead of directly. NoProxyListTests has no full-length-prefix row.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/NoProxyList.cs:98:<= -Member PrefixMatches -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the -Site command: the mutant was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
