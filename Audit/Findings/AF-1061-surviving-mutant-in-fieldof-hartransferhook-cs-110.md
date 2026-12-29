---
id: AF-1061
title: Surviving mutant in FieldOf (HarTransferHook.cs:110): colon < 0 ? string.Empty -> colon <= 0 ? string.Empty
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:FieldOf-lt:surviving-mutant
reproduction: mutation Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110:<
task: BL-6965
tasks: BL-6965
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: mechanical
closed-by: 2026-12-28_1510.md
---
# AF-1061 - Surviving mutant in FieldOf (HarTransferHook.cs:110): colon < 0 ? string.Empty -> colon <= 0 ? string.Empty

## Summary

High finding from the quality auditor at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110`: Surviving mutant in FieldOf (HarTransferHook.cs:110): colon < 0 ? string.Empty -> colon <= 0 ? string.Empty. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110`

Mutant colon < 0 ? string.Empty -> colon <= 0 ? string.Empty survived every test in the twin .UnitTests project (seed 875604 sample). A header line that starts with a colon (":value") has its value dropped from the HAR file. No test gives FieldOf a line with the colon first.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:110:< -Member FieldOf -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the -Site command: the mutant, now at line 115, was killed. Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
