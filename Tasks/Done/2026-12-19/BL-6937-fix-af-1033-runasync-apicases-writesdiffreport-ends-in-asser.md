---
id: BL-6937
title: Fix AF-1033: RunAsync_ApiCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6937 — Fix AF-1033: RunAsync_ApiCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1033 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1033 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs:28`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs:28`

Line 33: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} does not name the reference curl 8.24.0 binary.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Api/ApiDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 33.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Decision: the test compares Curl with real curl, so a missing reference binary now fails it (`Assert.Fail` naming `CURL_DIFFERENTIAL_REFERENCE` and saying there is no real curl to compare with) instead of ending in `Assert.Inconclusive`; and after the report is written it fails when any case differs (`Assert.IsEmpty` of the differing case names). `[TestCategory("Integration")]` stays. BL-6937..BL-6941 share this pattern; a shared helper (for example a `DifferentialBinaries.RequireReference()` and a `DifferentialReportWriter`-side assertion in `Host/DifferentialBinaries.cs`) would cover all 14 tests, but that file is shared with lanes 4 and 8, so each test file was fixed on its own.

Proved by hand with the `DifferentialHostTests` form of the change (same code in all five): with `CURL_DIFFERENTIAL_REFERENCE` unset the test fails with the clear message; with the reference set to the installed curl 8.22.0 and Curl under test the test fails ("Curl differs from the reference curl in 2 case(s): echo-silent, echo-verbose"); with `CURL_DIFFERENTIAL_OURS` and `CURL_DIFFERENTIAL_REFERENCE` both the same curl the test passes. Build of the IntegrationTests project with -warnaserror: 0 warnings, 0 errors. Reproduction: `Select-String ... -Pattern 'Assert.Inconclusive'` finds nothing.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Assert.Inconclusive replaced by Assert.Fail and a fail on any differing case; proved by hand
