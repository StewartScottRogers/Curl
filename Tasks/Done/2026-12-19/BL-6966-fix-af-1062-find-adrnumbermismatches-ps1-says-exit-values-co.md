---
id: BL-6966
title: Fix AF-1062: Find-AdrNumberMismatches.ps1 says exit values come from CurlExitCode.cs in the tree, but its depth-2 search no longer finds the file, so two of its three checks never fire
priority: High
assignee: Claude
pipeline: docs
depends-on: []
touches: []
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6966 — Fix AF-1062: Find-AdrNumberMismatches.ps1 says exit values come from CurlExitCode.cs in the tree, but its depth-2 search no longer finds the file, so two of its three checks never fire

## Goal

The defect the audit office reported as AF-1062 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1062 (High, truthfulness auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Audit/Tools/Find-AdrNumberMismatches.ps1:59`

Location: `Audit/Tools/Find-AdrNumberMismatches.ps1:59`

Help line 13: 'The value comes from CurlExitCode.cs in the tree'. Line 59: 'Get-ChildItem -LiteralPath $Tree -Recurse -Depth 2 -Filter 'CurlExitCode.cs''. Since the nested layout (ADR-1540) the file is Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlExitCode.cs, three folders below the root, so the scan reports 'exitCodesKnown': 0. With no values, exit-name-mismatch and exit-not-in-code never fire, and it printed only 29 title-exit-mismatch candidates. A copy in the scratch folder with only -Depth 4 changed found 87 exit codes and 35 exit-not-in-code candidates more. An auditor that trusts the output reads every ADR as clean of those two checks.

Reproduction: the finding's reproduction runs an audit office tool, which a lane may not run; the audit office reruns it on the re-audit. Prove the fix with a test instead.

The finding closes only when a later re-audit by the truthfulness auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] A fast test fails on the code as the evidence above describes it and passes after the fix; Notes name the test.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Fixed on the `audit` branch, d84c30fed2 (PR #510), by an interactive session (an audit path). The script tries `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlExitCode.cs` first, then a `-Depth 5` search that skips `Fixtures`, `bin` and `obj`, and warns when it finds no values.
- The test is the script's own `-SelfTest`, whose fixture `CurlExitCode.cs` now sits at the nested path. The pre-fix script fails it (exit codes 0, 4 of 6 checks FAIL); the fixed one passes all 6.
- Real tree after the fix: 1625 ADRs, 87 exit codes known (was 0), 35 exit-not-in-code and 29 title-exit-mismatch candidates, matching the finding's measurement.
- The change is a PowerShell script on an audit path: no C# changed, so `dotnet build` and the fast tests are unaffected.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Interactive session: audit path Criteria at claim: cce9bcd4 9742157d.
- 2026-12-19: Doing -> Done. Fixed on audit d84c30fed2 (PR #510); -SelfTest proves it
