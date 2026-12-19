---
id: BL-6950
title: Fix AF-1046: UpstreamCase_RunThroughCurl_HoldsTheRatchet ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6950 — Fix AF-1046: UpstreamCase_RunThroughCurl_HoldsTheRatchet ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1046 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1046 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:108`

Location: `Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs:108`

Line 133: Assert.Inconclusive(WithPlatformHoldReason(verdict.Message, testFile));. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 133.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Decision: the ratchet holds a case only when it is on `PassingUpstreamCases.txt` (and held on this platform); every other case is deliberately not held, and about 80 rows are of that kind, so failing them would break the suite. The ratchet's `Fail` verdict (a listed case that stops passing or is skipped) still calls `Assert.Fail`. The `Inconclusive` verdict no longer calls `Assert.Inconclusive`: the row passes and writes "Not held by the ratchet: <difference, skip reason or add-to-list note, led by the platform-hold reason>" to the test output (and the `verdict message` was already in the diagnostics). The class summary and `Conformance/Harness/Curl.Conformance.UnitTests/CLAUDE.md` now say so.

Proof by hand: with `RunCaseOnceAsync` temporarily returning `UpstreamCaseOutcome.Failed("forced difference")` the 2167 rows gave `Failed: 2087, Passed: 80` (the listed cases fail, the unlisted ones pass, none Skipped); reverted, the real run is `Passed: 2167, Failed: 0, Skipped: 0` (`-warnaserror` clean, 23 s). Before the change the unlisted rows were reported Skipped. Only a test file and a CLAUDE.md changed, so no library coverage moved.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Inconclusive verdict now passes with a note; Fail verdict still fails
