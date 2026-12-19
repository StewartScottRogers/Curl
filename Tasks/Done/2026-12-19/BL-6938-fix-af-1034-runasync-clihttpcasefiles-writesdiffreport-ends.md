---
id: BL-6938
title: Fix AF-1034: RunAsync_CliHttpCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6938 — Fix AF-1034: RunAsync_CliHttpCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1034 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1034 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs:28`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs:28`

Line 33: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} does not name the reference curl 8.24.0 binary.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/Cases/CliHttp/CliHttpDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 33.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Same fix as BL-6937 (see its Notes for the decision and the shared-file remark): `Assert.Inconclusive` became `Assert.Fail` naming `CURL_DIFFERENTIAL_REFERENCE`, and the test now also fails when any case differs from the reference curl. `[TestCategory("Integration")]` stays. Proved by hand: with the reference variable unset the test fails with "CURL_DIFFERENTIAL_REFERENCE is not set, so there is no real curl to compare Curl with"; the differ-fails and same-binary-passes behaviour was proved with the identical assertion in `DifferentialHostTests` (BL-6941's file, same code) because a full run of this test replays every CLI HTTP case. Build with -warnaserror: clean.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Assert.Inconclusive replaced by Assert.Fail and a fail on any differing case; proved by hand
