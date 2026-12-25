---
id: AF-1033
title: RunAsync_ApiCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: accepted
reason: Accepted under Stewart's standing accept of 2026-11-02.
key: quality:Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs:RunAsync_ApiCases_WritesDiffReport:ignored-test
reproduction: none
task: BL-6937
tasks: BL-6937
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed:
closed-how:
closed-by:
---
# AF-1033 - RunAsync_ApiCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs:28`: RunAsync_ApiCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs:28`

Line 33: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} does not name the reference curl 8.24.0 binary.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 33.

## Re-audits

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
