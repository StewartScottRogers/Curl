---
id: BL-6949
title: Fix AF-1045: InProcessCurl_ConnectionReuseCase_Passes ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6949 — Fix AF-1045: InProcessCurl_ConnectionReuseCase_Passes ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1045 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1045 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs:28`

Location: `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs:28`

Line 44: Assert.Inconclusive(outcome.Detail);. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.ConnectionReuseCases.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 44.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Decision: the eight connection-reuse cases run on every platform (http/2 since BL-3268), so a case skipped for another platform's feature is a failure. The `RunsOnlyOnAnotherPlatform` branch with `Assert.Inconclusive` is deleted; a Skipped outcome already fails the following `Assert.AreEqual(Passed, outcome.Kind, outcome.Detail)`, which now carries the skip reason.

Proof by hand: temporarily made `RunReuseCaseOnceAsync` return `UpstreamCaseOutcome.SkippedOnThisPlatform("needs Schannel")`: all 16 rows failed (`Failed: 16`, each with "needs Schannel"; before the change they were Inconclusive). Reverted; the real run is `Passed: 16, Failed: 0, Skipped: 0` with `-warnaserror` clean. Only a test file changed, so no library coverage moved.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Inconclusive branch removed; a skipped reuse case now fails
