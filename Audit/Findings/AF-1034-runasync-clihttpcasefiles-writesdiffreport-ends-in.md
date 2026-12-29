---
id: AF-1034
title: RunAsync_CliHttpCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs:RunAsync_CliHttpCaseFiles_WritesDiffReport:ignored-test
reproduction: none
task: BL-6938
tasks: BL-6938
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1034 - RunAsync_CliHttpCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs:28`: RunAsync_CliHttpCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs:28`

Line 33: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} does not name the reference curl 8.24.0 binary.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 33.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction: Select-String finds no Assert.Inconclusive.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
