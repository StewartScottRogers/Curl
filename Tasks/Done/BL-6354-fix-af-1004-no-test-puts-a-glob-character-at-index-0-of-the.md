---
id: BL-6354
title: Fix AF-1004: No test puts a glob character at index 0 of the URL, so --globoff can be lost there
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.OpenApi.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6354 — Fix AF-1004: No test puts a glob character at index 0 of the URL, so --globoff can be lost there

## Goal

The defect the audit office reported as AF-1004 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1004 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57`

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs:57`

'arguments.AddRange(url.AsSpan().IndexOfAny("[]{}") >= 0 ? ["--globoff"] : []);' mutated to '> 0' survived. Url() accepts any server URL containing '://', so a server such as '{scheme}://h' starts with '{'. The mutant then leaves out --globoff and curl globs the URL. Arguments_UrlWithGlobCharacters_TurnsGlobbingOff only covers a bracket in the query.

Reproduction: the audit office's mutation test changed `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs line 57` as the evidence above describes (the mutant operator is `>=`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Extension.OpenApi.UnitLibrary/OpenApiRequest.cs line 57`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by OpenApiRequestTests.Arguments_ServerUrlStartingWithAGlobCharacter_TurnsGlobbingOff: mutant applied by hand, test fails; reverted, all 164 pass.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane-5 working Criteria at claim: 60739e22 9742157d.
- 2026-12-04: Added the test; mutant killed by hand; build, fast tests and quality clean.
- 2026-12-04: Doing -> Done. test added, mutant killed
