---
id: AF-1060
title: Surviving mutant in Redacted (HarTransferHook.cs:43): at < 0 ? url -> at <= 0 ? url
auditor: quality
severity: High
status: closed
reason: Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
key: quality:Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:Redacted-lt:surviving-mutant
reproduction: mutation Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43:<
task: BL-7567
tasks: BL-6964, BL-7567
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-30
closed-how: mechanical
closed-by: 2026-12-30_1323.md
---
# AF-1060 - Surviving mutant in Redacted (HarTransferHook.cs:43): at < 0 ? url -> at <= 0 ? url

## Summary

High finding from the quality auditor at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43`: Surviving mutant in Redacted (HarTransferHook.cs:43): at < 0 ? url -> at <= 0 ? url. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43`

Mutant at < 0 ? url -> at <= 0 ? url survived every test in the twin .UnitTests project (seed 875604 sample). With <=, a URL whose user info is empty (http://@host/) is no longer rewritten with the redaction marker, so the HAR file records it differently. No test has an @ directly after the authority start.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs:43:< -Member Redacted -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: yes | Ran the -Site command: the mutant at HarTransferHook.cs:43 survived. The code has moved, so line 43 is now firstDelimiter < 0 -> <= 0 in the same member, Redacted. The expression in the title, at < 0 ? url, is now at line 47, and its mutant was killed in a separate -Site run. What remains is the line 43 mutant.
- 2026-12-30 | 2026-12-30_1323.md | reproduces: no | Ran the -Site command: killed (HarTransferHook.cs:43 `<`, Redacted). Runner's targeted mutation rerun on the clean audited commit: killed.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-30: accepted -> closed. Re-audit 2026-12-30_1323.md: the reproduction no longer reproduces, and the runner's targeted mutant was killed on the clean audited commit.
