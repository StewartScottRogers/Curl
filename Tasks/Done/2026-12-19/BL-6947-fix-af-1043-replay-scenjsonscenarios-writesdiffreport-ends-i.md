---
id: BL-6947
title: Fix AF-1043: Replay_ScenJsonScenarios_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlScenarios/LibcurlScenarioDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6947 — Fix AF-1043: Replay_ScenJsonScenarios_WritesDiffReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1043 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1043 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlScenarios/LibcurlScenarioDifferentialTests.cs:27`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlScenarios/LibcurlScenarioDifferentialTests.cs:27`

Line 31: Assert.Inconclusive($"{ReferenceLibraryVariable} does not name the reference libcurl 8.24.0 library.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlScenarios/LibcurlScenarioDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 31.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Decision: the test compares Curl's Libcurl with real libcurl, so a missing reference is a failure, not a skip. `Assert.Inconclusive` became `Assert.Fail` naming the unset `CURL_DIFFERENTIAL_REFERENCE_LIBCURL` and what it is for; `[TestCategory("Integration")]` kept (the fast suite never runs it). The class summary no longer says "Inconclusive".

Proof by hand: before the change, running the test with the variable unset reported Inconclusive; after, `dotnet test ... --filter FullyQualifiedName~LibcurlScenarioDifferentialTests` gives `Failed: 1` with the message "The reference libcurl 8.24.0 library is missing: CURL_DIFFERENTIAL_REFERENCE_LIBCURL is not set, so Curl cannot be compared with real libcurl." The reproduction `Assert.Inconclusive` search finds 0 matches. Build with `-warnaserror` clean; only an IntegrationTests file changed, so no library coverage moved.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Assert.Inconclusive replaced by Assert.Fail naming the missing reference libcurl
