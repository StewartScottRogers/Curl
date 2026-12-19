---
id: BL-6941
title: Fix AF-1037: RunAsync_InlineEchoCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Host/DifferentialHostTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6941 — Fix AF-1037: RunAsync_InlineEchoCases_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1037 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1037 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Host/DifferentialHostTests.cs:19`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Host/DifferentialHostTests.cs:19`

Line 24: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} does not name the reference curl 8.24.0 binary.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Host/DifferentialHostTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 24.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Same fix as BL-6937 (see its Notes for the decision and the shared-file remark). This is the test the three-way proof was run on: with `CURL_DIFFERENTIAL_REFERENCE` unset it fails with "is not set, so there is no real curl to compare Curl with"; with the reference set to the installed curl 8.22.0 and Curl under test it fails ("Curl differs from the reference curl in 2 case(s): echo-silent, echo-verbose"); with `CURL_DIFFERENTIAL_OURS` and `CURL_DIFFERENTIAL_REFERENCE` both set to the same curl it passes (1 passed). `[TestCategory("Integration")]` stays. Build with -warnaserror: clean. The reproduction `Select-String ... -Pattern 'Assert.Inconclusive'` on this file finds nothing.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Assert.Inconclusive replaced by Assert.Fail and a fail on any differing case; proved by hand
