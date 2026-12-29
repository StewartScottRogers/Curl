---
id: AF-1045
title: InProcessCurl_ConnectionReuseCase_Passes ends in Assert.Inconclusive, so it can pass as skipped
auditor: quality
severity: Low
status: closed
reason: Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
key: quality:Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs:InProcessCurl_ConnectionReuseCase_Passes:ignored-test
reproduction: none
task: BL-6949
tasks: BL-6949
found: 2026-12-19
found-at: 2370b0128cc2bff505670b5ff81808bfc598d8c6
scorecard: 2026-12-19_0307.md
duplicate-of:
closed: 2026-12-28
closed-how: reliable-reaudit
closed-by: 2026-12-28_1510.md
---
# AF-1045 - InProcessCurl_ConnectionReuseCase_Passes ends in Assert.Inconclusive, so it can pass as skipped

## Summary

Low finding from the quality auditor at `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs:28`: InProcessCurl_ConnectionReuseCase_Passes ends in Assert.Inconclusive, so it can pass as skipped. Reported by an auditor flagged unreliable in 2026-12-19_0307.md.

## Evidence

Location: `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs:28`

Line 44: Assert.Inconclusive(outcome.Detail);. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

## Reproduction

Run from the repository root:

```powershell
Select-String -Path Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 44.

## Re-audits

- 2026-12-28 | 2026-12-28_1510.md | reproduces: no | Ran the reproduction: Select-String finds no Assert.Inconclusive.

## Log

- 2026-12-19: filed proposed.
- 2026-12-19: proposed -> accepted. Accepted under Stewart's standing accept of 2026-11-02.
- 2026-12-28: accepted -> closed. Re-audit 2026-12-28_1510.md: the reproduction no longer reproduces.
