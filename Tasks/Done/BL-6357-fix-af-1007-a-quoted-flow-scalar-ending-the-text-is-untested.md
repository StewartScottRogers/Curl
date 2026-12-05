---
id: BL-6357
title: Fix AF-1007: A quoted flow scalar ending the text is untested; the error for an unclosed flow collection can change
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extension.OpenApi.UnitLibrary]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6357 — Fix AF-1007: A quoted flow scalar ending the text is untested; the error for an unclosed flow collection can change

## Goal

The defect the audit office reported as AF-1007 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1007 (Low, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272`

Location: `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs:272`

'return at <= text.Length ? text[start..at] : throw new FormatException("a quoted scalar is not closed");' mutated to '<' survived. When the closing quote is the last character (for example an unclosed '["a"'), the mutant reports 'a quoted scalar is not closed' instead of 'a flow collection entry is not followed by , or ]'.

Reproduction: the audit office's mutation test changed `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs line 272` as the evidence above describes (the mutant operator is `<=`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Curl.Extension.OpenApi.UnitLibrary/OpenApiYaml.cs line 272`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by OpenApiYamlTests.ToJson_FlowSequenceEndingAfterAQuotedScalar_ReportsTheMissingSeparatorNotAnUnclosedQuote: mutant applied by hand, test fails; reverted, all 164 pass.

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. lane-5 working Criteria at claim: 32f37254 9742157d.
- 2026-12-04: Added the test; mutant killed by hand; build, fast tests and quality clean.
- 2026-12-04: Doing -> Done. test added, mutant killed
