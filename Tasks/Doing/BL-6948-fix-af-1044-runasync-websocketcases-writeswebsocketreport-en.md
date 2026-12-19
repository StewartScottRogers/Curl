---
id: BL-6948
title: Fix AF-1044: RunAsync_WebSocketCases_WritesWebSocketReport ends in Assert.Inconclusive, so it can pass as skipped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlWebSocket/LibcurlWebSocketDifferentialTests.cs]
requirement: none
created: 2026-12-19
completed:
---
# BL-6948 — Fix AF-1044: RunAsync_WebSocketCases_WritesWebSocketReport ends in Assert.Inconclusive, so it can pass as skipped

## Goal

The defect the audit office reported as AF-1044 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1044 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlWebSocket/LibcurlWebSocketDifferentialTests.cs:40`

Location: `Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlWebSocket/LibcurlWebSocketDifferentialTests.cs:40`

Line 44: Assert.Inconclusive($"{ReferenceLibraryVariable} does not name the reference libcurl 8.24.0 shared library.");. Under that condition the test reports inconclusive and checks nothing; CI counts it as skipped, not failed.

Reproduction, from the finding:

Run from the repository root:

```powershell
Select-String -Path Conformance/Differential/Curl.Conformance.Differential.IntegrationTests/LibcurlWebSocket/LibcurlWebSocketDifferentialTests.cs -Pattern 'Assert.Inconclusive' -SimpleMatch
```

- Expected: No Assert.Inconclusive: the test runs its check on every platform or is excluded by an OS condition attribute.
- Actual: Assert.Inconclusive at line 44.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [ ] The finding's reproduction, run from the repository root, gives the expected result, not the actual one it recorded.
- [ ] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: b49d23ab 9742157d.
