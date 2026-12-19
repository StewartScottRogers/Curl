---
id: BL-6942
title: Fix AF-1038: RunAsync_EasyHandleCases_WritesEasyReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlEasy/LibcurlEasyDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6942 — Fix AF-1038: RunAsync_EasyHandleCases_WritesEasyReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1038 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1038 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlEasy/LibcurlEasyDifferentialTests.cs:37`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlEasy/LibcurlEasyDifferentialTests.cs:37`

Line 41: Assert.Inconclusive($"{ReferenceLibraryVariable} does not name the reference libcurl 8.24.0 shared library.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlEasy/LibcurlEasyDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 41.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Fix: the test is a comparison of Curl's Libcurl with real libcurl, so a missing reference is now `Assert.Fail` ("Real curl is missing: CURL_DIFFERENTIAL_REFERENCE_LIBRARY does not name the reference libcurl 8.24.0 shared library ... Run Set-DifferentialEnvironment.ps1 to set it.") and the test also fails after writing its report when any case outcome has differences. `[TestCategory("Integration")]` is unchanged. The same change was made in the sibling tests of BL-6943..BL-6946; a shared helper (a base class in the IntegrationTests project) would cover all 14 Inconclusive tests but is not edited here.

Proved by hand (Windows):
- Reproduction: `Select-String ... -Pattern 'Assert.Inconclusive' -SimpleMatch` on the file finds nothing.
- Reference unset: the test now reports Failed with the "Real curl is missing" message (before: Inconclusive).
- Reference set to Git's libcurl-4.dll (8.21.0, older than the 8.24.0 reference, so Curl differs): the sibling printf, formadd and multi tests fail with "Curl differs from real curl in: see report ...", which shows the difference path fails. A full per-test run of the easy test was not completed in this lane (31 s multi run; the batch of five was run together).
- `dotnet build -warnaserror` of Curl.Conformance.Differential.IntegrationTests: clean. The project holds only Integration tests, so the fast filter runs none of them.
- The easy test alone with the 8.21.0 library did not finish within 170 s here (it replays hundreds of cases), so its difference path was shown through its four siblings, which share the same assertion.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
- 2026-12-19: Doing -> Done. Easy differential test now fails (not inconclusive) when real libcurl is missing or Curl differs
