---
id: BL-6946
title: Fix AF-1042: Run_PrintfScenarios_WritesPrintfReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlPrintf/LibcurlPrintfDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6946 — Fix AF-1042: Run_PrintfScenarios_WritesPrintfReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1042 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1042 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlPrintf/LibcurlPrintfDifferentialTests.cs:32`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlPrintf/LibcurlPrintfDifferentialTests.cs:32`

Line 36: Assert.Inconclusive($"{ReferenceLibraryVariable} does not name the reference libcurl 8.24.0 shared library.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlPrintf/LibcurlPrintfDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 36.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Fix: same as BL-6942. A missing reference libcurl is now `Assert.Fail("Real curl is missing: ... Run Set-DifferentialEnvironment.ps1 to set it.")` and the test fails after writing its report when any input file's scenarios differ from real libcurl's. `[TestCategory("Integration")]` and the Windows-only `[OSCondition]` kept (the other-OS exclusion is by attribute). A shared base class or helper in the IntegrationTests project would cover all 14 Inconclusive tests; not edited here.

Proved by hand (Windows): the reproduction (`Select-String ... Assert.Inconclusive`) finds nothing in the file. With the variable unset the test Fails with the "Real curl is missing" message (was Inconclusive). With it set to Git's libcurl-4.dll 8.21.0 (not the 8.24.0 reference, so Curl differs) the test Fails with "Curl differs from real curl in: see report ...". `dotnet build -warnaserror` of the IntegrationTests project is clean; it holds only Integration tests, so the fast filter runs none of them.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Differential test now fails (not inconclusive) when real libcurl is missing or Curl differs
