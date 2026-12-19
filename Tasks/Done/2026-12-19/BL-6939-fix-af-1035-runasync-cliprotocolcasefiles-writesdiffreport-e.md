---
id: BL-6939
title: Fix AF-1035: RunAsync_CliProtocolCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/CliProtocols/CliProtocolsDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6939 — Fix AF-1035: RunAsync_CliProtocolCaseFiles_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1035 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1035 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/CliProtocols/CliProtocolsDifferentialTests.cs:52`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/CliProtocols/CliProtocolsDifferentialTests.cs:52`

Line 58: Assert.Inconclusive($"{DifferentialBinaries.ReferenceVariable} and {PkiVariable} must name the reference curl 8.24.0 binary and the tester's pki directory.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/CliProtocols/CliProtocolsDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 58.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Same fix as BL-6937 (see its Notes for the decision and the shared-file remark): `Assert.Inconclusive` became `Assert.Fail` naming `CURL_DIFFERENTIAL_REFERENCE` and `CURL_DIFFERENTIAL_PKI` (both are needed), and the test now also fails when any case differs from the reference curl. `[TestCategory("Integration")]` stays. Proved by hand: with both variables unset the test fails with "CURL_DIFFERENTIAL_REFERENCE and CURL_DIFFERENTIAL_PKI must both be set ... there is no real curl to compare Curl with without them". The differ-fails and same-binary-passes behaviour was proved with the identical assertion in `DifferentialHostTests` (BL-6941's file), because a full run needs the tester's pki directory and replays every protocol case. Build with -warnaserror: clean.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Assert.Inconclusive replaced by Assert.Fail and a fail on any differing case; proved by hand
