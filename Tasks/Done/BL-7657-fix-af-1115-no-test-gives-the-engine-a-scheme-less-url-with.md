---
id: BL-7657
title: Fix AF-1115: No test gives the engine a scheme-less URL with :// in its query
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7657 — Fix AF-1115: No test gives the engine a scheme-less URL with :// in its query

## Goal

The defect the audit office reported as AF-1115 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1115 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384`

Location: `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs:384`

`char.IsAsciiLetter(text[0]) && text.IndexOfAnyExcept(SchemeCharacters) < 0` survives with `||`. For `example.com/r?u=http://x` the text before the first colon is `example.com/r?u=http`; the mutant takes it as an explicit scheme, so IsExtensionUrl calls a plain HTTP URL an extension's, and PostFieldsDataOf hands its CURLOPT_POSTFIELDS over as extension data.

Reproduction: the audit office's mutation test changed `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs line 384` as the evidence above describes (the mutant operator is `&&`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs line 384`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

- Commit 48b6c237ad. Added the DataRow "example.com/r?u=http://x" to TransferSettingsOf_PostFieldsOnACurlSchemeOrNoScheme_LeaveNoPostData, the test that kills it; with line 384's && changed to || by hand it fails (1 of 3), and reverted it passes. Engine unit tests 3927 passed, 7 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 09fba163 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
