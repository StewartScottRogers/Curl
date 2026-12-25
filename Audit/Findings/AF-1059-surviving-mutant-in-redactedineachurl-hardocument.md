---
id: AF-1059
title: Surviving mutant in RedactedInEachUrl (HarDocument.cs:200): authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length
auditor: quality
severity: High
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:RedactedInEachUrl-lt:surviving-mutant
reproduction: mutation Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200:<
task: BL-6963
tasks: BL-6963
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1059 - Surviving mutant in RedactedInEachUrl (HarDocument.cs:200): authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length

## Summary

High finding from the quality auditor at `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200`: Surviving mutant in RedactedInEachUrl (HarDocument.cs:200): authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200`

Mutant authorityLength < 0 ? value.Length -> authorityLength <= 0 ? value.Length survived every test in the twin .UnitTests project (seed 875604 sample). For a URL with an empty authority (for example file:///a@b), the mutant scans the rest of the value for @ and redacts a path as if it held user info, which changes the bytes of the HAR file written. No test has an empty-authority URL.

## Reproduction

Run from the repository root:

```powershell
powershell -NoProfile -File Audit/Tools/Invoke-MutationTest.ps1 -Site Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs:200:< -Member RedactedInEachUrl -ExcludeBaselineFailures -TimeoutSeconds 600
```

- Expected: killed
- Actual: survived

## Re-audits

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
